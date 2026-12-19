using System.Net;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.Storage;

namespace Tcms.IntegrationTests.Documentation;

/// <summary>
/// <c>POST /projects/{projectId}/artifacts/files</c> and the download beside it: the bytes arrive with the registration and leave with it.
/// Ported from <c>backend/src/test/java/com/tcms/documentation/ArtifactFileEndpointTest.java</c>, one nested fixture per Java
/// <c>@Nested</c> class.
/// </summary>
/// <remarks>
/// What the Java class catches: the gate lost on the upload path; a register row and its file not pointing at each other; bytes
/// surviving the row; an upload rendered as though it were a link; a <c>FILE</c> row with no file; and the download as an oracle. The
/// four tests that asked the <c>AttachmentStore</c> are split: what HTTP shows is <c>Registration</c> and <c>Removal</c>, on both
/// targets, and the store's own answer is <c>RegistrationInProcess</c> and <c>RemovalInProcess</c>, since compose's blob volume is not
/// reachable from here. Not in the Java class: <c>Anonymous</c>.
/// </remarks>
public static class ArtifactFileEndpointTests
{
    /// <summary><see cref="ArtifactSeeder"/>'s world with Lead, Engineer, Viewer and Outsider signed in.</summary>
    [Category("BothBackends")]
    public abstract class UploadFixture : BothBackendsTest
    {
        protected ArtifactWorld World { get; private set; } = null!;

        protected DocPageWorld Tenants => World.Tenants;

        protected Guid Banking => World.Tenants.Banking;

        protected string Lead { get; private set; } = string.Empty;

        protected string Engineer { get; private set; } = string.Empty;

        protected string Viewer { get; private set; } = string.Empty;

        protected string Outsider { get; private set; } = string.Empty;

        [SetUp]
        public async Task SeedTheRegister()
        {
            World = await new ArtifactSeeder(Seed).SeedAsync(Cancellation);
            Lead = await SessionTokenProvider.SignInAsync(World.Tenants.Lead, Api, Cancellation);
            Engineer = await SessionTokenProvider.SignInAsync(World.Tenants.Engineer, Api, Cancellation);
            Viewer = await SessionTokenProvider.SignInAsync(World.Tenants.Viewer, Api, Cancellation);
            Outsider = await SessionTokenProvider.SignInAsync(World.Tenants.Outsider, Api, Cancellation);
        }
    }

    public sealed class Idempotency : UploadFixture
    {
        [Test]
        public async Task Should_StoreOneAttachment_When_AKeyIsRepeated()
        {
            var key = $"intent-{Ids.NewId():N}";
            var payload = ArtifactBodies.ProjectUpload("Environment", "Environment guide");

            var first = await Api.Artifacts(Lead).UploadRawAsync(Banking, payload, "guide.pdf", "application/pdf", "one"u8.ToArray(), key, Cancellation);
            var retry = await Api.Artifacts(Lead).UploadRawAsync(Banking, payload, "guide.pdf", "application/pdf", "one"u8.ToArray(), key, Cancellation);

            Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.Created), first.Content);
            Assert.That(retry.StatusCode, Is.EqualTo(HttpStatusCode.OK), retry.Content);
            var attachments = await DocRows.ArtifactAttachmentCountAsync(Tenants.Acme, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(ApiClient.Deserialize<Artifact>(retry).Id, Is.EqualTo(ApiClient.Deserialize<Artifact>(first).Id));
                Assert.That(attachments, Is.EqualTo(1), "a replay that skipped only the artifact would still leave a second blob's row");
            });
        }

        [Test]
        public async Task Should_StoreBothFiles_When_TheKeyDiffers()
        {
            var payload = ArtifactBodies.ProjectUpload("Environment", "Environment guide");

            var first = await Api.Artifacts(Lead).UploadRawAsync(
                Banking, payload, "guide.pdf", "application/pdf", "one"u8.ToArray(), $"intent-{Ids.NewId():N}", Cancellation);
            var second = await Api.Artifacts(Lead).UploadRawAsync(
                Banking, payload, "guide.pdf", "application/pdf", "two"u8.ToArray(), $"intent-{Ids.NewId():N}", Cancellation);

            Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.Created), first.Content);
            Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.Created), second.Content);
            Assert.That(await DocRows.ArtifactAttachmentCountAsync(Tenants.Acme, Cancellation), Is.EqualTo(2));
        }
    }

    public sealed class Gates : UploadFixture
    {
        [Test]
        public async Task Should_Answer201AndWriteBothRows_When_AnEngineerUploadsAtProjectScope()
        {
            var response = await Api.Artifacts(Engineer).UploadRawAsync(
                Banking,
                ArtifactBodies.ProjectUpload("Strategy", "Test strategy"),
                "strategy.pdf",
                "application/pdf",
                "PDF"u8.ToArray(),
                null,
                Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
            var artifacts = await DocRows.ArtifactCountAsync(Tenants.Acme, Cancellation);
            var attachments = await DocRows.ArtifactAttachmentCountAsync(Tenants.Acme, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(artifacts, Is.EqualTo(1));
                Assert.That(attachments, Is.EqualTo(1));
            });
        }

        [Test]
        public async Task Should_Answer403AndWriteNeitherRow_When_AViewerUploadsAtPlanScope()
        {
            var body = new CaseBody().With("scope", "PLAN").With("category", "Strategy").With("title", "Anything");

            var response = await Api.Artifacts(Viewer).UploadRawAsync(
                Banking, body, "notes.pdf", "application/pdf", "PDF"u8.ToArray(), null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
            var artifacts = await DocRows.ArtifactCountAsync(Tenants.Acme, Cancellation);
            var attachments = await DocRows.ArtifactAttachmentCountAsync(Tenants.Acme, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(artifacts, Is.Zero, "a 403 that wrote the row anyway");
                Assert.That(attachments, Is.Zero);
            });
        }

        [Test]
        public async Task Should_Answer201_When_AnEngineerUploadsAtPlanScope()
        {
            var response = await Api.Artifacts(Engineer).UploadRawAsync(
                Banking,
                ArtifactBodies.PlanUpload(World.Plan, "SignOff", "Release sign-off"),
                "signoff.pdf",
                "application/pdf",
                "SIGNED"u8.ToArray(),
                null,
                Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
            Assert.That(ApiClient.Deserialize<Artifact>(response).Kind, Is.EqualTo(ArtifactKind.FILE));
        }

        [Test]
        public async Task Should_Answer403AndWriteNothing_When_AViewerUploadsAtProjectScope()
        {
            var response = await Api.Artifacts(Viewer).UploadRawAsync(
                Banking, ArtifactBodies.ProjectUpload("TestData", "Seed data"), "seed.csv", "text/csv", "a,b"u8.ToArray(), null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
            var artifacts = await DocRows.ArtifactCountAsync(Tenants.Acme, Cancellation);
            var attachments = await DocRows.ArtifactAttachmentCountAsync(Tenants.Acme, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(artifacts, Is.Zero);
                Assert.That(attachments, Is.Zero);
            });
        }
    }

    public sealed class Registration : UploadFixture
    {
        [Test]
        public async Task Should_WriteBothRowsPointingAtEachOther_When_AFileIsUploaded()
        {
            var response = await Api.Artifacts(Lead).UploadRawAsync(
                Banking,
                ArtifactBodies.ProjectUpload("Environment", "Environment guide").With("description", "How to stand up staging"),
                "environment.md",
                "text/markdown",
                Encoding.UTF8.GetBytes("# Staging"),
                null,
                Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
            var artifact = ApiClient.Deserialize<Artifact>(response);
            var file = await DocRows.ArtifactFileAsync(Tenants.Acme, artifact.Id, Cancellation);
            var download = await Api.Artifacts(Lead).ContentRawAsync(Banking, artifact.Id, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(artifact.Kind, Is.EqualTo(ArtifactKind.FILE));
                Assert.That(artifact.Filename, Is.EqualTo("environment.md"));
                Assert.That(artifact.SizeBytes, Is.EqualTo(9));
                Assert.That(artifact.Status, Is.EqualTo(ArtifactStatus.ACTIVE));
                Assert.That(artifact.UpdatedBy.DisplayName, Is.EqualTo("L. Lead"), "resolved outside the transaction it names nobody");
                Assert.That(file.OwnerType, Is.EqualTo("ARTIFACT"));
                Assert.That(file.OwnerId, Is.EqualTo(artifact.Id));
                Assert.That(download.StatusCode, Is.EqualTo(HttpStatusCode.OK), "the url the register serves serves bytes");
                Assert.That(download.Content, Is.EqualTo("# Staging"));
                Assert.That(artifact.Url, Is.EqualTo($"/api/v1/projects/{Banking:D}/artifacts/{artifact.Id:D}/content"));
            });
        }

        [Test]
        public async Task Should_ServeTheDownloadAsAnAttachment_When_AFileIsDownloaded()
        {
            var plan = await Api.Artifacts(Lead).UploadAsync(
                Banking, ArtifactBodies.ProjectUpload("Environment", "quarter-plan.xlsx"), "quarter-plan.xlsx", Cancellation);

            var download = await Api.Artifacts(Lead).ContentRawAsync(Banking, plan.Id, Cancellation);

            Assert.That(download.StatusCode, Is.EqualTo(HttpStatusCode.OK), download.Content);
            Assert.That(ApiClient.Header(download, "Content-Disposition"), Is.EqualTo("attachment; filename=\"quarter-plan.xlsx\""));
        }

        [Test]
        public async Task Should_Answer400AndWriteNeitherRow_When_ThePartIsEmpty()
        {
            var response = await Api.Artifacts(Lead).UploadRawAsync(
                Banking, ArtifactBodies.ProjectUpload("TestData", "Nothing"), "empty.bin", "application/octet-stream", [], null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            var artifacts = await DocRows.ArtifactCountAsync(Tenants.Acme, Cancellation);
            var attachments = await DocRows.ArtifactAttachmentCountAsync(Tenants.Acme, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(ApiClient.ErrorFields(response), Is.EqualTo(new[] { "file" }));
                Assert.That(artifacts, Is.Zero);
                Assert.That(attachments, Is.Zero);
            });
        }

        [Test]
        public async Task Should_Answer400OnThePlan_When_ThePlanIsNotThisProjects()
        {
            var response = await Api.Artifacts(Lead).UploadRawAsync(
                Banking,
                ArtifactBodies.PlanUpload(Ids.NewId(), "SignOff", "Sign-off"),
                "signoff.pdf",
                "application/pdf",
                "PDF"u8.ToArray(),
                null,
                Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            var attachments = await DocRows.ArtifactAttachmentCountAsync(Tenants.Acme, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(ApiClient.ErrorFields(response), Is.EqualTo(new[] { "planId" }));
                Assert.That(attachments, Is.Zero);
            });
        }
    }

    public sealed class Register : UploadFixture
    {
        [Test]
        public async Task Should_RenderNameSizeAndDownload_When_AFileSitsBesideALink()
        {
            var upload = await Api.Artifacts(Lead).UploadAsync(
                Banking, ArtifactBodies.ProjectUpload("Environment", "topology.png"), "topology.png", Cancellation);
            var reference = await Api.Artifacts(Lead).CreateAsync(
                Banking, ArtifactBodies.ProjectLink("Tooling", "Runbook", "https://example.test/runbook"), Cancellation);

            var rows = await Api.Artifacts(Lead).ListAsync(Banking, Cancellation);

            Assert.That(rows.Select(row => row.Id), Is.EquivalentTo(new[] { upload.Id, reference.Id }));
            var file = rows.Single(row => row.Id == upload.Id);
            var link = rows.Single(row => row.Id == reference.Id);
            Assert.Multiple(() =>
            {
                Assert.That(file.Filename, Is.EqualTo("topology.png"));
                Assert.That(file.SizeBytes, Is.EqualTo(21));
                Assert.That(file.Url, Does.EndWith($"/artifacts/{upload.Id:D}/content"));
                Assert.That(link.Kind, Is.EqualTo(ArtifactKind.EXTERNAL_URL));
                Assert.That(link.Filename, Is.Null);
                Assert.That(link.SizeBytes, Is.Null);
                Assert.That(link.Url, Is.EqualTo("https://example.test/runbook"));
            });
        }

        [Test]
        public async Task Should_KeyEachNameToItsOwnRow_When_ThreeFilesAreListed()
        {
            var first = await Api.Artifacts(Lead).UploadAsync(Banking, ArtifactBodies.ProjectUpload("Environment", "one.txt"), "one.txt", Cancellation);
            var second = await Api.Artifacts(Lead).UploadAsync(Banking, ArtifactBodies.ProjectUpload("Environment", "two.txt"), "two.txt", Cancellation);
            var third = await Api.Artifacts(Lead).UploadAsync(
                Banking, ArtifactBodies.ProjectUpload("Environment", "three.txt"), "three.txt", Cancellation);

            var rows = await Api.Artifacts(Lead).ListAsync(Banking, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(rows.Single(row => row.Id == first.Id).Filename, Is.EqualTo("one.txt"));
                Assert.That(rows.Single(row => row.Id == second.Id).Filename, Is.EqualTo("two.txt"));
                Assert.That(rows.Single(row => row.Id == third.Id).Filename, Is.EqualTo("three.txt"));
            });
        }
    }

    public sealed class Removal : UploadFixture
    {
        [Test]
        public async Task Should_RemoveBothRowsAndTheDownload_When_AFileIsUnregistered()
        {
            var obsolete = await Api.Artifacts(Lead).UploadAsync(
                Banking, ArtifactBodies.ProjectUpload("Environment", "obsolete.pdf"), "obsolete.pdf", Cancellation);

            var response = await Api.Artifacts(Lead).DeleteRawAsync(Banking, obsolete.Id, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), response.Content);
            var artifacts = await DocRows.ArtifactCountAsync(Tenants.Acme, Cancellation);
            var attachments = await DocRows.ArtifactAttachmentCountAsync(Tenants.Acme, Cancellation);
            var download = await Api.Artifacts(Lead).ContentRawAsync(Banking, obsolete.Id, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(artifacts, Is.Zero);
                Assert.That(attachments, Is.Zero, "a delete that takes the register row and leaves the blob row");
                Assert.That(download.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), download.Content);
            });
        }

        [Test]
        public async Task Should_Answer403AndKeepTheFile_When_AViewerUnregisters()
        {
            var signed = await Api.Artifacts(Lead).UploadAsync(
                Banking, ArtifactBodies.ProjectUpload("Environment", "signoff.pdf"), "signoff.pdf", Cancellation);

            var response = await Api.Artifacts(Viewer).DeleteRawAsync(Banking, signed.Id, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
            var artifacts = await DocRows.ArtifactCountAsync(Tenants.Acme, Cancellation);
            var download = await Api.Artifacts(Lead).ContentRawAsync(Banking, signed.Id, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(artifacts, Is.EqualTo(1));
                Assert.That(download.Content, Is.EqualTo("bytes of signoff.pdf"));
            });
        }

        [Test]
        public async Task Should_LeaveTheUploadAlone_When_AReferenceIsRemoved()
        {
            var keep = await Api.Artifacts(Lead).UploadAsync(
                Banking, ArtifactBodies.ProjectUpload("Environment", "keep-me.pdf"), "keep-me.pdf", Cancellation);
            var link = await Api.Artifacts(Lead).CreateAsync(
                Banking, ArtifactBodies.ProjectLink("Tooling", "Runbook", "https://example.test/runbook"), Cancellation);

            var response = await Api.Artifacts(Lead).DeleteRawAsync(Banking, link.Id, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), response.Content);
            var attachments = await DocRows.ArtifactAttachmentCountAsync(Tenants.Acme, Cancellation);
            var download = await Api.Artifacts(Lead).ContentRawAsync(Banking, keep.Id, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(attachments, Is.EqualTo(1));
                Assert.That(download.Content, Is.EqualTo("bytes of keep-me.pdf"));
            });
        }
    }

    public sealed class Scoping : UploadFixture
    {
        [Test]
        public async Task Should_Answer200_When_AViewerDownloads()
        {
            var guide = await Api.Artifacts(Lead).UploadAsync(
                Banking, ArtifactBodies.ProjectUpload("Environment", "guide.pdf"), "guide.pdf", Cancellation);

            var download = await Api.Artifacts(Viewer).ContentRawAsync(Banking, guide.Id, Cancellation);

            Assert.That(download.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"there is no download key: {download.Content}");
        }

        [Test]
        public async Task Should_Answer404_When_TheArtifactIsAReference()
        {
            var link = await Api.Artifacts(Lead).CreateAsync(
                Banking, ArtifactBodies.ProjectLink("Tooling", "Runbook", "https://example.test/runbook"), Cancellation);

            var download = await Api.Artifacts(Lead).ContentRawAsync(Banking, link.Id, Cancellation);

            Assert.That(download.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), download.Content);
        }

        [Test]
        public async Task Should_Answer404_When_AskedThroughASiblingProject()
        {
            var guide = await Api.Artifacts(Lead).UploadAsync(
                Banking, ArtifactBodies.ProjectUpload("Environment", "guide.pdf"), "guide.pdf", Cancellation);

            var download = await Api.Artifacts(Lead).ContentRawAsync(Tenants.Locked, guide.Id, Cancellation);

            Assert.That(download.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), download.Content);
        }

        [Test]
        public async Task Should_Answer404WithNoBody_When_AnotherCompanyAsks()
        {
            var guide = await Api.Artifacts(Lead).UploadAsync(
                Banking, ArtifactBodies.ProjectUpload("Environment", "guide.pdf"), "guide.pdf", Cancellation);

            var download = await Api.Artifacts(Outsider).ContentRawAsync(Tenants.UmbraBanking, guide.Id, Cancellation);

            Assert.That(download.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), download.Content);
            Assert.That(download.Content, Is.Null.Or.Empty, "a 403 would confirm the id names something real");
        }
    }

    /// <summary>The store halves of the Java's four <c>AttachmentStore</c> tests.</summary>
    [Category("DotnetOnly")]
    public abstract class UploadInProcessFixture : DotnetOnlyTest
    {
        private ApiClient? api;

        protected ArtifactWorld World { get; private set; } = null!;

        protected string Lead { get; private set; } = string.Empty;

        protected string Viewer { get; private set; } = string.Empty;

        protected ApiClient Api => api ?? throw new InvalidOperationException("The client is not open; SeedTheRegister has not run.");

        protected IAttachmentStore Store => App.Services.GetRequiredService<IAttachmentStore>();

        protected DocumentationProbe Rows => new(Postgres.OwnerConnectionString);

        [SetUp]
        public async Task SeedTheRegister()
        {
            api = ApiClient.ForHost(App);
            World = await new ArtifactSeeder(Seed).SeedAsync(Cancellation);
            Lead = await SessionTokenProvider.SignInAsync(World.Tenants.Lead, Api, Cancellation);
            Viewer = await SessionTokenProvider.SignInAsync(World.Tenants.Viewer, Api, Cancellation);
        }

        [TearDown]
        public void CloseTheClient()
        {
            api?.Dispose();
        }
    }

    public sealed class RegistrationInProcess : UploadInProcessFixture
    {
        [Test]
        public async Task Should_StoreTheBytes_When_AFileIsUploaded()
        {
            var guide = await Api.Artifacts(Lead).UploadAsync(
                World.Tenants.Banking, ArtifactBodies.ProjectUpload("Environment", "environment.md"), "environment.md", Cancellation);

            var file = await Rows.ArtifactFileAsync(World.Tenants.Acme, guide.Id, Cancellation);

            Assert.That(Store.Exists(file.StorageKey), Is.True);
        }
    }

    public sealed class RemovalInProcess : UploadInProcessFixture
    {
        [Test]
        public async Task Should_DestroyTheBytes_When_AFileIsUnregistered()
        {
            var obsolete = await Api.Artifacts(Lead).UploadAsync(
                World.Tenants.Banking, ArtifactBodies.ProjectUpload("Environment", "obsolete.pdf"), "obsolete.pdf", Cancellation);
            var file = await Rows.ArtifactFileAsync(World.Tenants.Acme, obsolete.Id, Cancellation);
            var before = Store.Exists(file.StorageKey);

            var response = await Api.Artifacts(Lead).DeleteRawAsync(World.Tenants.Banking, obsolete.Id, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), response.Content);
            Assert.Multiple(() =>
            {
                Assert.That(before, Is.True);
                Assert.That(Store.Exists(file.StorageKey), Is.False, "a deletion that keeps the bytes did not delete");
            });
        }

        [Test]
        public async Task Should_KeepTheBytes_When_AViewerUnregisters()
        {
            var signed = await Api.Artifacts(Lead).UploadAsync(
                World.Tenants.Banking, ArtifactBodies.ProjectUpload("Environment", "signoff.pdf"), "signoff.pdf", Cancellation);
            var file = await Rows.ArtifactFileAsync(World.Tenants.Acme, signed.Id, Cancellation);

            var response = await Api.Artifacts(Viewer).DeleteRawAsync(World.Tenants.Banking, signed.Id, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
            Assert.That(Store.Exists(file.StorageKey), Is.True);
        }

        [Test]
        public async Task Should_KeepTheOtherUploadsBytes_When_AReferenceIsRemoved()
        {
            var keep = await Api.Artifacts(Lead).UploadAsync(
                World.Tenants.Banking, ArtifactBodies.ProjectUpload("Environment", "keep-me.pdf"), "keep-me.pdf", Cancellation);
            var file = await Rows.ArtifactFileAsync(World.Tenants.Acme, keep.Id, Cancellation);
            var link = await Api.Artifacts(Lead).CreateAsync(
                World.Tenants.Banking, ArtifactBodies.ProjectLink("Tooling", "Runbook", "https://example.test/runbook"), Cancellation);

            var response = await Api.Artifacts(Lead).DeleteRawAsync(World.Tenants.Banking, link.Id, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), response.Content);
            Assert.That(Store.Exists(file.StorageKey), Is.True);
        }
    }

    [Category("BothBackends")]
    public sealed class Anonymous : BothBackendsTest
    {
        private const string Any = "11111111-1111-4111-8111-111111111111";

        [TestCase(Method.Post, "files")]
        [TestCase(Method.Get, Any + "/content")]
        public async Task Should_Answer401_When_TheCallerIsAnonymous(Method method, string path)
        {
            var response = await Api.Operations(string.Empty).SendRawAsync(method, $"/api/v1/projects/{Any}/artifacts/{path}", Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        }
    }
}

using System.Net;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.Storage;

namespace Tcms.IntegrationTests.Documentation;

/// <summary>
/// <c>/projects/{projectId}/doc-pages/{pageId}/attachments</c> — content, so <c>doc:edit</c> and not <c>doc:publish</c>. Ported from
/// <c>backend/src/test/java/com/tcms/documentation/DocPageAttachmentEndpointTest.java</c>, one nested fixture per Java <c>@Nested</c>
/// class.
/// </summary>
/// <remarks>
/// What the Java class caught: the gate drifting to <c>doc:publish</c>; an authorship arm creeping into the delete; a write reaching
/// across the three path segments; an edit swallowing the file list; bytes outliving the row; and <c>uploadedBy</c> answering null
/// because it was resolved outside the transaction. The two tests that asked the <c>AttachmentStore</c> are split: what HTTP shows is
/// <c>Writes</c>, on both targets, and the store's own answer is <c>WritesInProcess</c>, since compose's blob volume is not reachable
/// from here. Not in the Java class: <c>Anonymous</c>.
/// </remarks>
public static class DocPageAttachmentEndpointTests
{
    /// <summary>
    /// <see cref="DocPageSeeder"/>'s world plus OtherLead, who holds the sibling project and only that, so its page can be authored;
    /// Lead also holds Umbra's project, so the cross-company <c>404</c> is tenancy refusing and not an absent grant. Four pages, made
    /// through the API.
    /// </summary>
    [Category("BothBackends")]
    public abstract class AttachmentFixture : BothBackendsTest
    {
        protected DocPageWorld World { get; private set; } = null!;

        protected string Lead { get; private set; } = string.Empty;

        protected string Engineer { get; private set; } = string.Empty;

        protected string Viewer { get; private set; } = string.Empty;

        protected string NoGrant { get; private set; } = string.Empty;

        protected DocPage Page { get; private set; } = null!;

        protected DocPage OtherPage { get; private set; } = null!;

        protected DocPage LockedPage { get; private set; } = null!;

        protected DocPage UmbraPage { get; private set; } = null!;

        [SetUp]
        public async Task SeedThePages()
        {
            var seeder = new DocPageSeeder(Seed);
            World = await seeder.SeedAsync(Cancellation);
            var otherLead = await seeder.MemberAsync(World.Acme, "doc-other", "O. Other", Cancellation);
            await Seed.ProjectGrantAsync(World.Acme, RoleIds.TestLead, otherLead.UserId, World.Locked, Cancellation);
            Lead = await SessionTokenProvider.SignInAsync(World.Lead, Api, Cancellation);
            await seeder.JoinUmbraAsync(World, Cancellation);
            Engineer = await SessionTokenProvider.SignInAsync(World.Engineer, Api, Cancellation);
            Viewer = await SessionTokenProvider.SignInAsync(World.Viewer, Api, Cancellation);
            NoGrant = await SessionTokenProvider.SignInAsync(World.NoGrant, Api, Cancellation);
            var others = await SessionTokenProvider.SignInAsync(otherLead, Api, Cancellation);
            var outsider = await SessionTokenProvider.SignInAsync(World.Outsider, Api, Cancellation);

            Page = await Api.DocPages(Lead).CreateAsync(World.Banking, DocPageBodies.Page("Checkout specification"), Cancellation);
            OtherPage = await Api.DocPages(Lead).CreateAsync(World.Banking, DocPageBodies.Page("Refunds specification"), Cancellation);
            LockedPage = await Api.DocPages(others).CreateAsync(World.Locked, DocPageBodies.Page("Internal notes"), Cancellation);
            UmbraPage = await Api.DocPages(outsider).CreateAsync(World.UmbraBanking, DocPageBodies.Page("Checkout specification"), Cancellation);
        }
    }

    public sealed class Gates : AttachmentFixture
    {
        [Test]
        public async Task Should_Answer201AndServeTheFile_When_AnEngineerAttaches()
        {
            var response = await Api.DocPageAttachments(Engineer).AttachRawAsync(
                World.Banking, Page.Id, "checkout-wireframe.png", "image/png", Encoding.UTF8.GetBytes("PNG!"), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
            var file = ApiClient.Deserialize<Attachment>(response);
            var served = await Api.DocPageAttachments(Engineer).ContentRawAsync(World.Banking, Page.Id, file.Id, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(file.Filename, Is.EqualTo("checkout-wireframe.png"));
                Assert.That(file.ContentType, Is.EqualTo("image/png"));
                Assert.That(file.SizeBytes, Is.EqualTo(4));
                Assert.That(file.UploadedBy!.Id, Is.EqualTo(World.Engineer.UserId), "resolved outside the transaction it names nobody and nothing throws");
                Assert.That(file.UploadedBy!.DisplayName, Is.EqualTo("E. Engineer"));
                Assert.That(ApiClient.Header(response, "Location"), Is.EqualTo(file.Url));
                Assert.That(served.StatusCode, Is.EqualTo(HttpStatusCode.OK), "the Location names something that serves bytes");
            });
        }

        [Test]
        public async Task Should_Publish_When_TheEngineerWhoAttachesAsks()
        {
            var response = await Api.DocPages(Engineer).SetStatusRawAsync(World.Banking, Page.Id, "PUBLISHED", Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"Test Engineer holds doc:edit and doc:publish: {response.Content}");
        }

        [Test]
        public async Task Should_Answer403AndWriteNothing_When_AViewerAttaches()
        {
            var response = await Api.DocPageAttachments(Viewer).AttachRawAsync(
                World.Banking, Page.Id, "notes.txt", "text/plain", "x"u8.ToArray(), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
            Assert.That(await DocRows.AttachmentCountAsync(World.Acme, Page.Id, Cancellation), Is.Zero);
        }

        [Test]
        public async Task Should_Answer204_When_AnEngineerRemovesALeadsFile()
        {
            var leadsFile = await Api.DocPageAttachments(Lead).AttachAsync(World.Banking, Page.Id, "lead-signoff.pdf", Cancellation);

            var response = await Api.DocPageAttachments(Engineer).RemoveRawAsync(World.Banking, Page.Id, leadsFile.Id, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), $"there is no OWN arm here: {response.Content}");
            Assert.That(await DocRows.AttachmentCountAsync(World.Acme, Page.Id, Cancellation), Is.Zero);
        }

        [Test]
        public async Task Should_Answer403AndKeepTheFile_When_AViewerRemoves()
        {
            var file = await Api.DocPageAttachments(Lead).AttachAsync(World.Banking, Page.Id, "spec.pdf", Cancellation);

            var response = await Api.DocPageAttachments(Viewer).RemoveRawAsync(World.Banking, Page.Id, file.Id, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
            Assert.That(await DocRows.AttachmentCountAsync(World.Acme, Page.Id, Cancellation), Is.EqualTo(1));
        }

        [Test]
        public async Task Should_ServeTheFileInline_When_AViewerDownloadsIt()
        {
            var file = await Api.DocPageAttachments(Lead).AttachAsync(World.Banking, Page.Id, "spec.pdf", Cancellation);

            var served = await Api.DocPageAttachments(Viewer).ContentRawAsync(World.Banking, Page.Id, file.Id, Cancellation);

            Assert.That(served.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"there is no attachment:read: {served.Content}");
            Assert.Multiple(() =>
            {
                Assert.That(served.Content, Is.EqualTo("hello"));
                Assert.That(ApiClient.Header(served, "Content-Disposition"), Is.EqualTo("inline; filename=\"spec.pdf\""));
            });
        }

        [Test]
        public async Task Should_Answer404_When_TheCallerHoldsNoGrant()
        {
            var response = await Api.DocPageAttachments(NoGrant).AttachRawAsync(
                World.Banking, Page.Id, "x.txt", "text/plain", "x"u8.ToArray(), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        }

        [Test]
        public async Task Should_StillAcceptFiles_When_ThePageIsArchived()
        {
            await Api.DocPages(Lead).SetStatusAsync(World.Banking, Page.Id, "ARCHIVED", Cancellation);

            var response = await Api.DocPageAttachments(Lead).AttachRawAsync(
                World.Banking, Page.Id, "late-addition.pdf", "application/pdf", "x"u8.ToArray(), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), $"there is deliberately no status arm: {response.Content}");
        }
    }

    public sealed class Scoping : AttachmentFixture
    {
        [Test]
        public async Task Should_Answer404AndWriteNothing_When_TheProjectIsNotTheCallers()
        {
            var response = await Api.DocPageAttachments(Lead).AttachRawAsync(
                World.Locked, LockedPage.Id, "x.txt", "text/plain", "x"u8.ToArray(), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
            Assert.That(await DocRows.AttachmentCountAsync(World.Acme, LockedPage.Id, Cancellation), Is.Zero);
        }

        [Test]
        public async Task Should_Answer404_When_ThePageIsNotInTheGrantedProject()
        {
            var response = await Api.DocPageAttachments(Lead).AttachRawAsync(
                World.Banking, LockedPage.Id, "x.txt", "text/plain", "x"u8.ToArray(), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        }

        [Test]
        public async Task Should_Answer404_When_AFileOfAnotherPageIsAskedThroughThisOne()
        {
            var onOther = await Api.DocPageAttachments(Lead).AttachAsync(World.Banking, OtherPage.Id, "other.txt", Cancellation);

            var download = await Api.DocPageAttachments(Lead).ContentRawAsync(World.Banking, Page.Id, onOther.Id, Cancellation);
            var remove = await Api.DocPageAttachments(Lead).RemoveRawAsync(World.Banking, Page.Id, onOther.Id, Cancellation);

            var stillThere = await DocRows.AttachmentCountAsync(World.Acme, OtherPage.Id, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(download.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), download.Content);
                Assert.That(remove.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), remove.Content);
                Assert.That(stillThere, Is.EqualTo(1), "the refused delete must not remove it from its real owner");
            });
        }

        [Test]
        public async Task Should_Answer404_When_ThePageIsAnotherCompanys()
        {
            var response = await Api.DocPageAttachments(Lead).AttachRawAsync(
                World.UmbraBanking, UmbraPage.Id, "x.txt", "text/plain", "x"u8.ToArray(), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
            Assert.That(await DocRows.AttachmentCountAsync(World.Umbra, UmbraPage.Id, Cancellation), Is.Zero);
        }
    }

    public sealed class Detail : AttachmentFixture
    {
        [Test]
        public async Task Should_ServeAnEmptyList_When_NothingIsAttached()
        {
            var page = await Api.DocPages(Lead).GetAsync(World.Banking, Page.Id, Cancellation);

            Assert.That(page.Attachments, Is.Not.Null.And.Empty, "a nullable list would hand the SPA two spellings of nothing");
        }

        [Test]
        public async Task Should_ListFilesOldestFirst_When_TwoAreAttached()
        {
            await Api.DocPageAttachments(Lead).AttachAsync(World.Banking, Page.Id, "first.txt", Cancellation);
            await Api.DocPageAttachments(Engineer).AttachAsync(World.Banking, Page.Id, "second.txt", Cancellation);

            var page = await Api.DocPages(Viewer).GetAsync(World.Banking, Page.Id, Cancellation);

            Assert.That(page.Attachments.Select(file => file.Filename), Is.EqualTo(new[] { "first.txt", "second.txt" }));
            Assert.That(page.Attachments[1].UploadedBy!.DisplayName, Is.EqualTo("E. Engineer"));
        }

        [Test]
        public async Task Should_NotListTheFile_When_AnotherPageIsRead()
        {
            await Api.DocPageAttachments(Lead).AttachAsync(World.Banking, Page.Id, "a.txt", Cancellation);

            var other = await Api.DocPages(Lead).GetAsync(World.Banking, OtherPage.Id, Cancellation);

            Assert.That(other.Attachments, Is.Empty);
        }

        [Test]
        public async Task Should_KeepTheList_When_ThePageIsEdited()
        {
            await Api.DocPageAttachments(Lead).AttachAsync(World.Banking, Page.Id, "wireframe.png", Cancellation);

            var edited = await Api.DocPages(Lead).EditAsync(World.Banking, Page.Id, DocPageBodies.Page("Checkout specification v2"), Cancellation);

            Assert.That(edited.Attachments.Select(file => file.Filename), Is.EqualTo(new[] { "wireframe.png" }), "the SPA renders this answer");
        }
    }

    public sealed class Writes : AttachmentFixture
    {
        [Test]
        public async Task Should_RemoveRowAndDownload_When_AFileIsDeleted()
        {
            var file = await Api.DocPageAttachments(Lead).AttachAsync(World.Banking, Page.Id, "private.pdf", Cancellation);

            var response = await Api.DocPageAttachments(Lead).RemoveRawAsync(World.Banking, Page.Id, file.Id, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), response.Content);
            var rows = await DocRows.AttachmentCountAsync(World.Acme, Page.Id, Cancellation);
            var download = await Api.DocPageAttachments(Lead).ContentRawAsync(World.Banking, Page.Id, file.Id, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(rows, Is.Zero, "a hard delete: the page itself is soft-deleted, its files are not");
                Assert.That(download.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), download.Content);
            });
        }

        [Test]
        public async Task Should_BuildTheStorageKeyFromServerIdsOnly_When_TheFilenameIsAPath()
        {
            var file = await Api.DocPageAttachments(Lead).AttachAsync(World.Banking, Page.Id, "../../../etc/passwd", Cancellation);

            var key = await DocRows.StorageKeyAsync(World.Acme, file.Id, Cancellation);
            var page = await Api.DocPages(Lead).GetAsync(World.Banking, Page.Id, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(key, Does.Match($"^{World.Acme:D}/{Page.Id:D}/[0-9a-f-]{{36}}$"), "the filename is a column and never part of a path");
                Assert.That(page.Attachments.Select(stored => stored.Filename), Is.EqualTo(new[] { "passwd" }));
            });
        }

        [Test]
        public async Task Should_Answer400OnTheFile_When_ThePartIsEmpty()
        {
            var response = await Api.DocPageAttachments(Lead).AttachRawAsync(World.Banking, Page.Id, "empty.txt", "text/plain", [], Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            var rows = await DocRows.AttachmentCountAsync(World.Acme, Page.Id, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(ApiClient.ErrorFields(response), Does.Contain("file"));
                Assert.That(rows, Is.Zero);
            });
        }

        [Test]
        public async Task Should_StoreTheGenericType_When_ThePartHasNone()
        {
            var response = await Api.DocPageAttachments(Lead).AttachRawAsync(World.Banking, Page.Id, "blob", null, "x"u8.ToArray(), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
            Assert.That(ApiClient.Deserialize<Attachment>(response).ContentType, Is.EqualTo("application/octet-stream"));
        }

        [Test]
        public async Task Should_KeepTheFilenameInTheTrail_When_AFileIsRemoved()
        {
            var file = await Api.DocPageAttachments(Lead).AttachAsync(World.Banking, Page.Id, "signed-off.pdf", Cancellation);
            var response = await Api.DocPageAttachments(Lead).RemoveRawAsync(World.Banking, Page.Id, file.Id, Cancellation);
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), response.Content);

            var actions = await CaseWrites.AuditActionsAsync(World.Acme, Cancellation);
            var removed = await DocRows.AuditChangesAsync(World.Acme, "doc_page.attachment.remove", Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(
                    actions.Where(action => action.StartsWith("doc_page.attachment.", StringComparison.Ordinal)),
                    Is.EqualTo(new[] { "doc_page.attachment.add", "doc_page.attachment.remove" }));
                Assert.That(removed, Does.Contain("signed-off.pdf"), "the only surviving statement that the file existed");
            });
        }

        [Test]
        public async Task Should_Answer409AndStillServeTheBytes_When_AnImageBlockShowsTheFile()
        {
            var file = await Api.DocPageAttachments(Lead).AttachAsync(World.Banking, Page.Id, "wireframe.png", Cancellation);
            await Api.DocPages(Lead).EditAsync(
                World.Banking,
                Page.Id,
                DocPageBodies.WithBlocks("Checkout specification", DocPageBodies.Image(null, "The checkout screen", file.Id)),
                Cancellation);

            var response = await Api.DocPageAttachments(Lead).RemoveRawAsync(World.Banking, Page.Id, file.Id, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
            var problem = ApiClient.Deserialize<Problem>(response);
            var rows = await DocRows.AttachmentCountAsync(World.Acme, Page.Id, Cancellation);
            var served = await Api.DocPageAttachments(Lead).ContentRawAsync(World.Banking, Page.Id, file.Id, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(problem.Detail, Does.Contain("image block"));
                Assert.That(problem.Detail, Does.Contain("Remove or repoint"));
                Assert.That(rows, Is.EqualTo(1));
                Assert.That(served.Content, Is.EqualTo("hello"), "the guard runs before the bytes, which do not come back");
            });
        }

        [Test]
        public async Task Should_ReleaseTheFile_When_ItsImageBlockIsRemoved()
        {
            var file = await Api.DocPageAttachments(Lead).AttachAsync(World.Banking, Page.Id, "wireframe.png", Cancellation);
            await Api.DocPages(Lead).EditAsync(
                World.Banking,
                Page.Id,
                DocPageBodies.WithBlocks("Checkout specification", DocPageBodies.Image(null, "The checkout screen", file.Id)),
                Cancellation);
            await Api.DocPages(Lead).EditAsync(World.Banking, Page.Id, DocPageBodies.WithBlocks("Checkout specification"), Cancellation);

            var response = await Api.DocPageAttachments(Lead).RemoveRawAsync(World.Banking, Page.Id, file.Id, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), response.Content);
            Assert.That(await DocRows.AttachmentCountAsync(World.Acme, Page.Id, Cancellation), Is.Zero);
        }

        [Test]
        public async Task Should_NameThePageByItsKeyInTheTrail_When_AFileIsAttached()
        {
            await Api.DocPageAttachments(Lead).AttachAsync(World.Banking, Page.Id, "diagram.svg", Cancellation);

            var added = await DocRows.AuditChangesAsync(World.Acme, "doc_page.attachment.add", Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(added, Does.Contain($"\"key\": \"{Page.Key}\""));
                Assert.That(added, Does.Contain("Checkout specification"));
            });
        }
    }

    /// <summary>The store halves of the Java's two <c>AttachmentStore</c> tests.</summary>
    [Category("DotnetOnly")]
    public sealed class WritesInProcess : DotnetOnlyTest
    {
        private ApiClient? api;
        private DocPageWorld world = null!;
        private string lead = string.Empty;
        private DocPage page = null!;

        private ApiClient Api => api ?? throw new InvalidOperationException("The client is not open; SeedThePage has not run.");

        private IAttachmentStore Store => App.Services.GetRequiredService<IAttachmentStore>();

        [SetUp]
        public async Task SeedThePage()
        {
            api = ApiClient.ForHost(App);
            world = await new DocPageSeeder(Seed).SeedAsync(Cancellation);
            lead = await SessionTokenProvider.SignInAsync(world.Lead, Api, Cancellation);
            page = await Api.DocPages(lead).CreateAsync(world.Banking, DocPageBodies.Page("Checkout specification"), Cancellation);
        }

        [TearDown]
        public void CloseTheClient()
        {
            api?.Dispose();
        }

        [Test]
        public async Task Should_RemoveTheBytes_When_AFileIsDeleted()
        {
            var file = await Api.DocPageAttachments(lead).AttachAsync(world.Banking, page.Id, "private.pdf", Cancellation);
            var key = await new DocumentationProbe(Postgres.OwnerConnectionString).StorageKeyAsync(world.Acme, file.Id, Cancellation);
            var before = Store.Exists(key);

            var response = await Api.DocPageAttachments(lead).RemoveRawAsync(world.Banking, page.Id, file.Id, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), response.Content);
            Assert.Multiple(() =>
            {
                Assert.That(before, Is.True);
                Assert.That(Store.Exists(key), Is.False, "a deletion that keeps the bytes did not delete");
            });
        }

        [Test]
        public async Task Should_KeepTheBytes_When_AnImageBlockStillShowsTheFile()
        {
            var file = await Api.DocPageAttachments(lead).AttachAsync(world.Banking, page.Id, "wireframe.png", Cancellation);
            var key = await new DocumentationProbe(Postgres.OwnerConnectionString).StorageKeyAsync(world.Acme, file.Id, Cancellation);
            await Api.DocPages(lead).EditAsync(
                world.Banking,
                page.Id,
                DocPageBodies.WithBlocks("Checkout specification", DocPageBodies.Image(null, "The checkout screen", file.Id)),
                Cancellation);

            var response = await Api.DocPageAttachments(lead).RemoveRawAsync(world.Banking, page.Id, file.Id, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
            Assert.That(Store.Exists(key), Is.True);
        }
    }

    [Category("BothBackends")]
    public sealed class Anonymous : BothBackendsTest
    {
        private const string Any = "11111111-1111-4111-8111-111111111111";

        [TestCase(Method.Post, "attachments")]
        [TestCase(Method.Delete, "attachments/" + Any)]
        [TestCase(Method.Get, "attachments/" + Any + "/content")]
        public async Task Should_Answer401_When_TheCallerIsAnonymous(Method method, string path)
        {
            var response = await Api.Operations(string.Empty)
                .SendRawAsync(method, $"/api/v1/projects/{Any}/doc-pages/{Any}/{path}", Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        }
    }
}

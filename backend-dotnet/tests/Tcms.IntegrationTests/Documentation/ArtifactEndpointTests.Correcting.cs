using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Documentation;

public static partial class ArtifactEndpointTests
{
    /// <summary>Alone, because one test re-qualifies a built-in role's grant, which is instance-wide catalogue data.</summary>
    [NonParallelizable]
    public sealed class Correcting : ArtifactFixture
    {
        private RoleQualifierOverride qualifiers = null!;

        [SetUp]
        public void WatchTheCatalogue()
        {
            qualifiers = new RoleQualifierOverride(Suite.OwnerConnectionString);
        }

        [TearDown]
        public async Task RestoreTheCatalogue()
        {
            await qualifiers.RestoreAsync(CancellationToken.None);
        }

        [Test]
        public async Task Should_CorrectTheThreeFields_When_ALeadEdits()
        {
            var guide = await Api.Artifacts(Lead).CreateAsync(Banking, ArtifactBodies.Url("Environment guide"), Cancellation);

            var response = await Api.Artifacts(Lead).EditRawAsync(
                Banking, guide.Id, ArtifactBodies.Edit("Environment guide (staging)", "Environment", "Now covers staging too."), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            var row = await Api.Artifacts(Lead).RowAsync(Banking, guide.Id, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(row.Title, Is.EqualTo("Environment guide (staging)"));
                Assert.That(row.Category, Is.EqualTo("Environment"));
                Assert.That(row.Description, Is.EqualTo("Now covers staging too."));
            });
        }

        [Test]
        public async Task Should_ClearTheDescription_When_NullIsSent()
        {
            var guide = await Api.Artifacts(Lead).CreateAsync(Banking, ArtifactBodies.Url("Environment guide"), Cancellation);
            await Api.Artifacts(Lead).EditRawAsync(Banking, guide.Id, ArtifactBodies.Edit("Environment guide", "Compliance", "A note."), Cancellation);
            Assert.That((await Api.Artifacts(Lead).RowAsync(Banking, guide.Id, Cancellation)).Description, Is.EqualTo("A note."));

            await Api.Artifacts(Lead).EditRawAsync(Banking, guide.Id, ArtifactBodies.Edit("Environment guide", "Compliance", null), Cancellation);

            Assert.That((await Api.Artifacts(Lead).RowAsync(Banking, guide.Id, Cancellation)).Description, Is.Null);
        }

        [Test]
        public async Task Should_KeepScopeKindAndPayload_When_TheBodyNamesThem()
        {
            var guide = await Api.Artifacts(Lead).CreateAsync(Banking, ArtifactBodies.Url("Environment guide"), Cancellation);
            var body = new CaseBody()
                .With("title", "Renamed")
                .With("category", "Tooling")
                .With("scope", "PLAN")
                .With("planId", World.Plan)
                .With("kind", "DOC_PAGE_REF")
                .With("url", "https://elsewhere.example.test/");

            var response = await Api.Artifacts(Lead).EditRawAsync(Banking, guide.Id, body, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            var row = await Api.Artifacts(Lead).RowAsync(Banking, guide.Id, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(row.Title, Is.EqualTo("Renamed"));
                Assert.That(row.Scope, Is.EqualTo(ArtifactScope.PROJECT));
                Assert.That(row.Kind, Is.EqualTo(ArtifactKind.EXTERNAL_URL));
                Assert.That(row.Url, Is.EqualTo("https://docs.example.test/environment-guide"));
            });
        }

        [Test]
        public async Task Should_Answer400OnTheTitle_When_ItIsBlank()
        {
            var guide = await Api.Artifacts(Lead).CreateAsync(Banking, ArtifactBodies.Url("Environment guide"), Cancellation);

            var response = await Api.Artifacts(Lead).EditRawAsync(Banking, guide.Id, ArtifactBodies.Edit("  ", "Compliance", null), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            var row = await Api.Artifacts(Lead).RowAsync(Banking, guide.Id, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(ApiClient.ErrorFields(response), Does.Contain("title"));
                Assert.That(row.Title, Is.EqualTo("Environment guide"));
            });
        }

        [Test]
        public async Task Should_Answer400OnTheTitle_When_ItIsOmitted()
        {
            var guide = await Api.Artifacts(Lead).CreateAsync(Banking, ArtifactBodies.Url("Environment guide"), Cancellation);

            var response = await Api.Artifacts(Lead).EditRawAsync(Banking, guide.Id, new CaseBody().With("category", "Tooling"), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.ErrorFields(response), Does.Contain("title"));
        }

        [Test]
        public async Task Should_Correct_When_TheArtifactIsSuperseded()
        {
            var original = await Api.Artifacts(Lead).CreateAsync(Banking, ArtifactBodies.Url("Sign-off"), Cancellation);
            await Api.Artifacts(Lead).CreateAsync(Banking, ArtifactBodies.Url("Sign-off v2").With("supersedes", original.Id), Cancellation);

            var response = await Api.Artifacts(Lead).EditRawAsync(
                Banking, original.Id, ArtifactBodies.Edit("Sign-off (superseded)", "SignOff", null), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            var row = await Api.Artifacts(Lead).RowAsync(Banking, original.Id, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(row.Title, Is.EqualTo("Sign-off (superseded)"));
                Assert.That(row.Status, Is.EqualTo(ArtifactStatus.SUPERSEDED));
            });
        }

        [Test]
        public async Task Should_Answer409_When_ASignOffIsEdited()
        {
            var signed = await Api.Artifacts(Lead).CreateAsync(Banking, ArtifactBodies.SignOff("January sign-off"), Cancellation);

            var response = await Api.Artifacts(Lead).EditRawAsync(
                Banking, signed.Id, ArtifactBodies.Edit("January sign-off v2", "SignOff", null), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
            var row = await Api.Artifacts(Lead).RowAsync(Banking, signed.Id, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(ApiClient.Deserialize<Problem>(response).Detail, Does.Contain("Supersede"));
                Assert.That(row.Title, Is.EqualTo("January sign-off"));
            });
        }

        [Test]
        public async Task Should_Answer403WithNoBody_When_AViewerEdits()
        {
            var guide = await Api.Artifacts(Lead).CreateAsync(Banking, ArtifactBodies.Url("Environment guide"), Cancellation);

            var response = await Api.Artifacts(Viewer).EditRawAsync(
                Banking, guide.Id, ArtifactBodies.Edit("Renamed", "Tooling", null), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
            Assert.That(response.Content, Is.Null.Or.Empty);
        }

        [Test]
        public async Task Should_Answer403OnTheScope_When_APlanScopedGrantCorrectsTheProjectsRow()
        {
            var projectRow = await Api.Artifacts(Lead).CreateAsync(Banking, ArtifactBodies.Url("Test strategy"), Cancellation);
            var planRow = await Api.Artifacts(Lead).CreateAsync(Banking, ArtifactBodies.Cycle(World.Plan, "Cycle snapshot"), Cancellation);
            await qualifiers.SetAsync(RoleIds.TestEngineer, "artifact:edit", "PLAN_SCOPE", Cancellation);

            var own = await Api.Artifacts(Engineer).EditRawAsync(
                Banking, planRow.Id, ArtifactBodies.Edit("Cycle snapshot v2", "Cycle", null), Cancellation);
            var refused = await Api.Artifacts(Engineer).EditRawAsync(
                Banking, projectRow.Id, ArtifactBodies.Edit("Renamed", "Compliance", null), Cancellation);

            Assert.That(own.StatusCode, Is.EqualTo(HttpStatusCode.OK), own.Content);
            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), refused.Content);
            Assert.That(ApiClient.ErrorFields(refused), Does.Contain("scope"));
        }

        [Test]
        public async Task Should_WriteNoAuditRow_When_NothingChanges()
        {
            var guide = await Api.Artifacts(Lead).CreateAsync(Banking, ArtifactBodies.Url("Environment guide"), Cancellation);

            var response = await Api.Artifacts(Lead).EditRawAsync(
                Banking, guide.Id, ArtifactBodies.Edit("Environment guide", "Compliance", null), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            var audits = await CaseWrites.AuditRowsAsync(Tenants.Acme, Cancellation);
            Assert.That(audits.Count(audit => audit.Action == "ARTIFACT_AMENDED"), Is.Zero);
        }

        [Test]
        public async Task Should_WriteOneAuditRow_When_AFieldChanges()
        {
            var guide = await Api.Artifacts(Lead).CreateAsync(Banking, ArtifactBodies.Url("Environment guide"), Cancellation);

            var response = await Api.Artifacts(Lead).EditRawAsync(
                Banking, guide.Id, ArtifactBodies.Edit("Environment guide v2", "Environment", null), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            var audits = await CaseWrites.AuditRowsAsync(Tenants.Acme, Cancellation);
            Assert.That(audits.Count(audit => audit.Action == "ARTIFACT_AMENDED"), Is.EqualTo(1));
        }

        [Test]
        public async Task Should_Answer404_When_AnotherProjectsArtifactIsEdited()
        {
            var locked = await Seed.ArtifactAsync(Tenants.Acme, Tenants.Locked, "Internal doc", Cancellation);

            var response = await Api.Artifacts(Lead).EditRawAsync(Banking, locked, ArtifactBodies.Edit("Renamed", "Tooling", null), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        }
    }

    [Category("BothBackends")]
    public sealed class Anonymous : BothBackendsTest
    {
        private const string Any = "11111111-1111-4111-8111-111111111111";

        [TestCase(Method.Get, "")]
        [TestCase(Method.Post, "")]
        [TestCase(Method.Patch, "/" + Any)]
        [TestCase(Method.Put, "/" + Any + "/status")]
        [TestCase(Method.Delete, "/" + Any)]
        public async Task Should_Answer401_When_TheCallerIsAnonymous(Method method, string path)
        {
            var response = await Api.Operations(string.Empty).SendRawAsync(method, $"/api/v1/projects/{Any}/artifacts{path}", Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        }
    }
}

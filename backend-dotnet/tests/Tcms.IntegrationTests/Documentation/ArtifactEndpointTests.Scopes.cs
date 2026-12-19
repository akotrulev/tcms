using System.Net;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Documentation;

public static partial class ArtifactEndpointTests
{
    public sealed class Inheritance : ArtifactFixture
    {
        [SetUp]
        public async Task RegisterOneAtEachScope()
        {
            await Api.Artifacts(Lead).CreateAsync(
                Banking, ArtifactBodies.ProjectLink("Environment", "Environment guide", "https://wiki.example.test/env"), Cancellation);
            await Api.Artifacts(Lead).CreateAsync(
                Banking,
                ArtifactBodies.PlanLink(World.Plan, "SignOff", "Release 1 sign-off", "https://sign.example.test/r1"),
                Cancellation);
        }

        [Test]
        public async Task Should_ListOnlyTheProjectsOwn_When_TheProjectRegisterIsRead()
        {
            var rows = await Api.Artifacts(Lead).ListAsync(Banking, Cancellation);

            Assert.That(rows.Select(row => row.Title), Is.EqualTo(new[] { "Environment guide" }));
            Assert.That(rows[0].Inherited, Is.False, "nothing is inherited when the project itself was asked for");
        }

        [Test]
        public async Task Should_ListBothWithTheProjectsFlagged_When_ThePlanRegisterIsRead()
        {
            var rows = await Api.Artifacts(Lead).ListForPlanAsync(Banking, World.Plan, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(rows.Select(row => row.Title), Is.EqualTo(new[] { "Release 1 sign-off", "Environment guide" }), "the plan's own first");
                Assert.That(rows.Select(row => row.Inherited), Is.EqualTo(new[] { false, true }));
            });
        }

        [Test]
        public async Task Should_ListOnlyTheInheritedRows_When_ThePlanIsAnotherProjects()
        {
            var rows = await Api.Artifacts(Lead).ListForPlanAsync(Banking, World.ForeignPlan, Cancellation);

            Assert.That(rows.Select(row => row.Title), Is.EqualTo(new[] { "Environment guide" }));
        }
    }

    public sealed class ScopeAgreement : ArtifactFixture
    {
        [Test]
        public async Task Should_Answer400_When_ThePlanScopeNamesNoPlan()
        {
            var response = await Api.Artifacts(Lead).ListRawAsync(Banking, "PLAN", null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.ErrorFields(response), Is.EqualTo(new[] { "planId" }));
        }

        [Test]
        public async Task Should_Answer400_When_TheProjectScopeNamesAPlan()
        {
            var response = await Api.Artifacts(Lead).ListRawAsync(Banking, "PROJECT", World.Plan, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.ErrorFields(response), Is.EqualTo(new[] { "planId" }));
        }

        [Test]
        public async Task Should_Answer400AndRegisterNothing_When_ThePlanIsAnotherProjects()
        {
            var response = await Api.Artifacts(Lead).CreateRawAsync(
                Banking,
                ArtifactBodies.PlanLink(World.ForeignPlan, "SignOff", "Wrong project's sign-off", "https://sign.example.test/x"),
                null,
                Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            var rows = await DocRows.ArtifactCountAsync(Tenants.Acme, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(ApiClient.ErrorFields(response), Is.EqualTo(new[] { "planId" }));
                Assert.That(rows, Is.Zero);
            });
        }

        [Test]
        public async Task Should_Answer400_When_AProjectScopeRegistrationCarriesAPlan()
        {
            var response = await Api.Artifacts(Lead).CreateRawAsync(
                Banking,
                ArtifactBodies.ProjectLink("Strategy", "Strategy", "https://wiki.example.test/s").With("planId", World.Plan),
                null,
                Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.ErrorFields(response), Is.EqualTo(new[] { "planId" }));
        }
    }

    public sealed class Kinds : ArtifactFixture
    {
        [Test]
        public async Task Should_Answer400OnTheUrl_When_TheSchemeIsJavascript()
        {
            var response = await Api.Artifacts(Lead).CreateRawAsync(
                Banking,
                ArtifactBodies.ProjectLink("Other", "Innocent looking", "javascript:alert(document.cookie)"),
                null,
                Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            var rows = await DocRows.ArtifactCountAsync(Tenants.Acme, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(ApiClient.ErrorFields(response), Is.EqualTo(new[] { "url" }));
                Assert.That(rows, Is.Zero);
            });
        }

        [Test]
        public async Task Should_NameTheUploadEndpoint_When_AFileIsRegisteredAsAReference()
        {
            var body = new CaseBody().With("scope", "PROJECT").With("category", "TestData").With("kind", "FILE").With("title", "Seed data");

            var response = await Api.Artifacts(Lead).CreateRawAsync(Banking, body, null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.Multiple(() =>
            {
                Assert.That(ApiClient.ErrorFields(response), Is.EqualTo(new[] { "kind" }));
                Assert.That(response.Content, Does.Contain("/artifacts/files"));
            });
        }

        [Test]
        public async Task Should_Answer400OnThePage_When_TheDocPageIsNotThisProjects()
        {
            var response = await Api.Artifacts(Lead).CreateRawAsync(
                Banking, ArtifactBodies.DocPageRef("Strategy", Ids.NewId()), null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.ErrorFields(response), Is.EqualTo(new[] { "docPageId" }));
        }

        [Test]
        public async Task Should_ReportEveryFieldAtOnce_When_SeveralAreWrong()
        {
            var body = new CaseBody().With("scope", "PLAN").With("category", string.Empty).With("kind", "EXTERNAL_URL").With("title", string.Empty);

            var response = await Api.Artifacts(Lead).CreateRawAsync(Banking, body, null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.ErrorFields(response), Is.EquivalentTo(new[] { "title", "category", "planId", "url" }));
        }
    }
}

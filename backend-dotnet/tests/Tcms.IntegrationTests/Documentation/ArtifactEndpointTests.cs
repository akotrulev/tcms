using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Documentation;

/// <summary>
/// The artifact register, <c>/projects/{projectId}/artifacts</c>: the two scopes, the inheritance and the gate. Ported from
/// <c>backend/src/test/java/com/tcms/documentation/ArtifactEndpointTest.java</c>, one nested fixture per Java <c>@Nested</c> class.
/// </summary>
/// <remarks>
/// What the Java class catches: the contributor's widening undone, so a Test Engineer is refused the project document every cycle
/// inherits; a plan register that omits the project's documents or returns them unflagged; a plan of another project accepted, which
/// no register can then show; a <c>javascript:</c> URL stored; and a <c>FILE</c> row registered with no bytes. Not in the Java class:
/// <c>Anonymous</c>.
/// </remarks>
public static partial class ArtifactEndpointTests
{
    /// <summary>
    /// <see cref="ArtifactSeeder"/>'s world, every persona signed in: Lead (Test Lead), Engineer (Test Engineer) and Viewer on Banking,
    /// NoGrant a member with nothing, Outsider a Test Lead in Umbra, and nobody on the sibling project Locked.
    /// </summary>
    [Category("BothBackends")]
    public abstract class ArtifactFixture : BothBackendsTest
    {
        protected ArtifactWorld World { get; private set; } = null!;

        protected DocPageWorld Tenants => World.Tenants;

        protected Guid Banking => World.Tenants.Banking;

        protected string Lead { get; private set; } = string.Empty;

        protected string Engineer { get; private set; } = string.Empty;

        protected string Viewer { get; private set; } = string.Empty;

        protected string NoGrant { get; private set; } = string.Empty;

        protected string Outsider { get; private set; } = string.Empty;

        [SetUp]
        public async Task SeedTheRegister()
        {
            World = await new ArtifactSeeder(Seed).SeedAsync(Cancellation);
            Lead = await SessionTokenProvider.SignInAsync(World.Tenants.Lead, Api, Cancellation);
            Engineer = await SessionTokenProvider.SignInAsync(World.Tenants.Engineer, Api, Cancellation);
            Viewer = await SessionTokenProvider.SignInAsync(World.Tenants.Viewer, Api, Cancellation);
            NoGrant = await SessionTokenProvider.SignInAsync(World.Tenants.NoGrant, Api, Cancellation);
            Outsider = await SessionTokenProvider.SignInAsync(World.Tenants.Outsider, Api, Cancellation);
        }
    }

    public sealed class Qualifier : ArtifactFixture
    {
        [Test]
        public async Task Should_Answer201_When_AnEngineerRegistersAtPlanScope()
        {
            var response = await Api.Artifacts(Engineer).CreateRawAsync(
                Banking,
                ArtifactBodies.PlanLink(World.Plan, "SignOff", "Release 1 sign-off", "https://sign.example.test/r1"),
                null,
                Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
            Assert.That(ApiClient.Deserialize<Artifact>(response).Scope, Is.EqualTo(ArtifactScope.PLAN));
        }

        [Test]
        public async Task Should_Answer201_When_AnEngineerRegistersAtProjectScope()
        {
            var response = await Api.Artifacts(Engineer).CreateRawAsync(
                Banking,
                ArtifactBodies.ProjectLink("Strategy", "Test strategy", "https://wiki.example.test/strategy"),
                null,
                Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), $"the contributor's artifact:edit is unqualified: {response.Content}");
            Assert.That(await DocRows.ArtifactCountAsync(Tenants.Acme, Cancellation), Is.EqualTo(1));
        }

        [Test]
        public async Task Should_Answer403AndRegisterNothing_When_AViewerRegisters()
        {
            var response = await Api.Artifacts(Viewer).CreateRawAsync(
                Banking,
                ArtifactBodies.ProjectLink("Strategy", "Test strategy", "https://wiki.example.test/strategy"),
                null,
                Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
            Assert.That(await DocRows.ArtifactCountAsync(Tenants.Acme, Cancellation), Is.Zero);
        }

        [Test]
        public async Task Should_ServeAQualifierPerKey_When_PermissionsAreRead()
        {
            var engineer = await Api.Me(Engineer).PermissionsAsync(Banking, HttpStatusCode.OK, Cancellation);
            var lead = await Api.Me(Lead).PermissionsAsync(Banking, HttpStatusCode.OK, Cancellation);
            var viewer = await Api.Me(Viewer).PermissionsAsync(Banking, HttpStatusCode.OK, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(engineer.Permissions.Single(held => held.Key == "artifact:edit").Qualifier, Is.EqualTo("ALL"));
                Assert.That(engineer.Permissions.Single(held => held.Key == "artifact:read").Qualifier, Is.EqualTo("ALL"));
                Assert.That(lead.Permissions.Single(held => held.Key == "artifact:edit").Qualifier, Is.EqualTo("ALL"));
                Assert.That(viewer.Permissions.Single(held => held.Key == "artifact:read").Qualifier, Is.EqualTo("ALL"));
                Assert.That(viewer.Permissions.Select(held => held.Key), Does.Not.Contain("artifact:edit"), "nobody's permission is an absent entry");
            });
        }

        [Test]
        public async Task Should_Answer403WithNoBody_When_AViewerIsRefused()
        {
            var response = await Api.Artifacts(Viewer).CreateRawAsync(
                Banking, ArtifactBodies.PlanLink(World.Plan, "SignOff", "Sign-off", "https://x.example.test/a"), null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
            Assert.That(response.Content, Is.Null.Or.Empty, "advice naming the scope field would mislead a caller with no artifact:edit");
        }

        [Test]
        public async Task Should_Answer201AtProjectScope_When_ALeadRegisters()
        {
            var response = await Api.Artifacts(Lead).CreateRawAsync(
                Banking,
                ArtifactBodies.ProjectLink("Strategy", "Test strategy", "https://wiki.example.test/strategy"),
                null,
                Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
            Assert.That(ApiClient.Deserialize<Artifact>(response).Scope, Is.EqualTo(ArtifactScope.PROJECT));
        }

        [Test]
        public async Task Should_ListTheProjectsArtifact_When_AnEngineerReads()
        {
            await Api.Artifacts(Lead).CreateAsync(
                Banking, ArtifactBodies.ProjectLink("Strategy", "Test strategy", "https://wiki.example.test/strategy"), Cancellation);

            var rows = await Api.Artifacts(Engineer).ListAsync(Banking, Cancellation);

            Assert.That(rows.Select(row => row.Title), Is.EqualTo(new[] { "Test strategy" }));
        }

        [Test]
        public async Task Should_Answer403AtBothScopes_When_AViewerRegisters()
        {
            var atPlan = await Api.Artifacts(Viewer).CreateRawAsync(
                Banking, ArtifactBodies.PlanLink(World.Plan, "SignOff", "Sign-off", "https://x.example.test/a"), null, Cancellation);
            var atProject = await Api.Artifacts(Viewer).CreateRawAsync(
                Banking, ArtifactBodies.ProjectLink("Strategy", "Strategy", "https://x.example.test/b"), null, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(atPlan.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), atPlan.Content);
                Assert.That(atProject.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), atProject.Content);
            });
        }
    }

    public sealed class Idempotency : ArtifactFixture
    {
        [Test]
        public async Task Should_Answer200WithTheSameArtifact_When_AKeyIsRepeated()
        {
            var key = $"intent-{Ids.NewId():N}";

            var first = await Api.Artifacts(Lead).CreateRawAsync(Banking, ArtifactBodies.Url("Test strategy"), key, Cancellation);
            var retry = await Api.Artifacts(Lead).CreateRawAsync(Banking, ArtifactBodies.Url("Test strategy"), key, Cancellation);

            Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.Created), first.Content);
            Assert.That(retry.StatusCode, Is.EqualTo(HttpStatusCode.OK), retry.Content);
            var rows = await DocRows.ArtifactCountAsync(Tenants.Acme, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(ApiClient.Deserialize<Artifact>(retry).Id, Is.EqualTo(ApiClient.Deserialize<Artifact>(first).Id));
                Assert.That(ApiClient.Header(retry, "Location"), Is.Null, "nothing was created by this request");
                Assert.That(rows, Is.EqualTo(1));
            });
        }

        [Test]
        public async Task Should_AnswerTheRowAsItStands_When_AnAmendedArtifactIsReplayed()
        {
            var key = $"intent-{Ids.NewId():N}";
            var first = await Api.Artifacts(Lead).CreateRawAsync(Banking, ArtifactBodies.Url("Test strategy"), key, Cancellation);
            Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.Created), first.Content);
            var amended = await Api.Artifacts(Lead).EditRawAsync(
                Banking, ApiClient.Deserialize<Artifact>(first).Id, ArtifactBodies.Edit("Test strategy (v2)", "Compliance", null), Cancellation);
            Assert.That(amended.StatusCode, Is.EqualTo(HttpStatusCode.OK), amended.Content);

            var retry = await Api.Artifacts(Lead).CreateRawAsync(Banking, ArtifactBodies.Url("Test strategy"), key, Cancellation);

            Assert.That(retry.StatusCode, Is.EqualTo(HttpStatusCode.OK), retry.Content);
            Assert.That(ApiClient.Deserialize<Artifact>(retry).Title, Is.EqualTo("Test strategy (v2)"), "a key is stored, not a response");
        }

        [Test]
        public async Task Should_RegisterAgain_When_TheKeyDiffers()
        {
            var first = await Api.Artifacts(Lead).CreateRawAsync(
                Banking, ArtifactBodies.Url("Test strategy"), $"intent-{Ids.NewId():N}", Cancellation);
            var second = await Api.Artifacts(Lead).CreateRawAsync(
                Banking, ArtifactBodies.Url("Test strategy"), $"intent-{Ids.NewId():N}", Cancellation);

            Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.Created), first.Content);
            Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.Created), second.Content);
            Assert.That(await DocRows.ArtifactCountAsync(Tenants.Acme, Cancellation), Is.EqualTo(2), "the header is not a dedupe on content");
        }

        [Test]
        public async Task Should_RegisterBoth_When_NoKeyIsSent()
        {
            await Api.Artifacts(Lead).CreateAsync(Banking, ArtifactBodies.Url("Test strategy"), Cancellation);
            await Api.Artifacts(Lead).CreateAsync(Banking, ArtifactBodies.Url("Test strategy"), Cancellation);

            Assert.That(await DocRows.ArtifactCountAsync(Tenants.Acme, Cancellation), Is.EqualTo(2));
        }

        [Test]
        public async Task Should_Answer404_When_AUsedKeyIsSentToAnUnreachableProject()
        {
            var key = $"intent-{Ids.NewId():N}";
            var first = await Api.Artifacts(Lead).CreateRawAsync(Banking, ArtifactBodies.Url("Shared name"), key, Cancellation);

            var elsewhere = await Api.Artifacts(Lead).CreateRawAsync(Tenants.Locked, ArtifactBodies.Url("Shared name"), key, Cancellation);

            Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.Created), first.Content);
            Assert.That(elsewhere.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), $"the replay sits inside the project gate: {elsewhere.Content}");
        }

        [Test]
        public async Task Should_Answer400OnTheHeader_When_TheKeyIsOver200Characters()
        {
            var response = await Api.Artifacts(Lead).CreateRawAsync(Banking, ArtifactBodies.Url("Test strategy"), new string('k', 201), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            var rows = await DocRows.ArtifactCountAsync(Tenants.Acme, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(ApiClient.ErrorFields(response), Does.Contain("Idempotency-Key"));
                Assert.That(rows, Is.Zero);
            });
        }

        [Test]
        public async Task Should_ReserveNothing_When_TheKeyIsBlank()
        {
            var spaces = await Api.Artifacts(Lead).CreateRawAsync(Banking, ArtifactBodies.Url("First"), "   ", Cancellation);
            var empty = await Api.Artifacts(Lead).CreateRawAsync(Banking, ArtifactBodies.Url("Second"), string.Empty, Cancellation);

            Assert.That(spaces.StatusCode, Is.EqualTo(HttpStatusCode.Created), spaces.Content);
            Assert.That(empty.StatusCode, Is.EqualTo(HttpStatusCode.Created), empty.Content);
            Assert.That(await DocRows.ArtifactCountAsync(Tenants.Acme, Cancellation), Is.EqualTo(2));
        }
    }
}

using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Repository;

/// <summary>
/// <c>PUT /projects/{projectId}/cases/{caseId}/quarantine</c> — the decision, its reason, and the role that must not have it. Ported
/// from <c>backend/src/test/java/com/tcms/repository/CaseQuarantineEndpointTest.java</c>, one .NET group of tests per Java nested
/// class (<c>Gate_</c>, <c>Body_</c>, <c>State_</c>).
/// </summary>
/// <remarks>
/// What the Java class caught: Automation Service able to quarantine the test its own results just failed (a leaked CI token could turn
/// a red suite green); a quarantine with no reason; an absent <c>quarantined</c> defaulting to a release; a repeated request being an
/// error; a write reaching across the two path segments; and a release that keeps the reason. Each test seeds two fresh companies, so
/// a quarantine one test writes is the test's own. The refusals assert their status first, so a refusal that never happened cannot
/// read as a case that was not quarantined.
/// </remarks>
[TestFixture]
[Category("BothBackends")]
public sealed class CaseQuarantineEndpointTests : BothBackendsTest
{
    private const string QuarantineWithReason = "{\"quarantined\": true, \"reason\": \"nope\"}";

    private CaseQuarantineWorld world = null!;
    private string lead = string.Empty;
    private string engineer = string.Empty;
    private string viewer = string.Empty;
    private string noGrant = string.Empty;
    private string robot = string.Empty;

    private CaseLifecycleWorld Crew => world.Crew;

    [SetUp]
    public async Task SeedTheCases()
    {
        world = await new CaseQuarantineSeeder(Seed).SeedAsync(Cancellation);
        lead = await IssuedSessionAsync(Crew.Lead, Crew.Acme);
        engineer = await IssuedSessionAsync(Crew.Engineer, Crew.Acme);
        viewer = await IssuedSessionAsync(Crew.Viewer, Crew.Acme);
        noGrant = await IssuedSessionAsync(Crew.NoGrant, Crew.Acme);
        robot = await IssuedSessionAsync(Crew.Robot, Crew.Acme);
    }

    [Test]
    public async Task Gate_Should_Answer403AndQuarantineNothing_When_AutomationServiceQuarantinesItsOwnRedTest()
    {
        var response = await Api.Cases(robot).QuarantineRawAsync(
            Crew.Banking, world.Flaky, "{\"quarantined\": true, \"reason\": \"it keeps failing\"}", Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), "case:edit, not the result:submit a CI token holds: a token that posts results and quarantines the tests they fail launders a red suite");
        Assert.That(await CaseWrites.QuarantinedAsync(Crew.Acme, world.Flaky, Cancellation), Is.Not.True, "a 403 that quarantined anyway is worse than either answer alone");
    }

    [Test]
    public async Task Gate_Should_LetAutomationServiceReadTheCase_When_ItsQuarantineIsRefused()
    {
        var response = await Api.Cases(robot).GetRawAsync(Crew.Banking, world.Flaky, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), "Automation Service holds case:read, so the refusal above is the permission and not a broken route or token");
    }

    [Test]
    public async Task Gate_Should_Answer200WithTheRow_When_ATestLeadQuarantines()
    {
        var flake = await Api.Cases(lead).QuarantineAsync(
            Crew.Banking, world.Flaky, "{\"quarantined\": true, \"reason\": \"Flaky on the payment gateway stub\"}", HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(flake.Quarantined, Is.True);
            Assert.That(flake.QuarantineReason, Is.EqualTo("Flaky on the payment gateway stub"));
            Assert.That(flake.QuarantinedBy?.Id, Is.EqualTo(Crew.Lead));
            Assert.That(flake.QuarantinedBy?.DisplayName, Is.Not.Empty, "resolved inside the service's transaction: an unset company names nobody");
            Assert.That(flake.QuarantinedAt, Is.Not.Null, "the database refuses a quarantine without a moment");
        });
    }

    [Test]
    public async Task Gate_Should_Answer200_When_ATestEngineerQuarantinesAColleaguesTest()
    {
        var response = await Api.Cases(engineer).QuarantineRawAsync(
            Crew.Banking, world.Flaky2, "{\"quarantined\": true, \"reason\": \"Times out on CI only\"}", Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), "case:edit carries no OWN qualifier: " + response.Content);
    }

    [Test]
    public async Task Gate_Should_Answer403AndLeaveTheCaseUntouched_When_AViewerQuarantines()
    {
        var response = await Api.Cases(viewer).QuarantineRawAsync(Crew.Banking, world.Flaky, QuarantineWithReason, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
        Assert.That(await CaseWrites.QuarantinedAsync(Crew.Acme, world.Flaky, Cancellation), Is.Not.True);
    }

    [Test]
    public async Task Gate_Should_NameThePermissionAndNeverThePermissionKey_When_AQuarantineIsForbidden()
    {
        var response = await Api.Cases(viewer).QuarantineRawAsync(Crew.Banking, world.Flaky, QuarantineWithReason, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.Body(response), Does.Not.Contain("case:edit"), "a key is not actionable by someone who cannot grant it to themselves");
            Assert.That(ApiClient.Body(response), Does.Contain("permission"));
        });
    }

    [Test]
    public async Task Gate_Should_Answer404_When_AMemberWithNoGrantQuarantines()
    {
        var response = await Api.Cases(noGrant).QuarantineRawAsync(Crew.Banking, world.Flaky, QuarantineWithReason, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "membership conveys nothing: 403 would confirm the project exists");
    }

    [Test]
    public async Task Gate_Should_Answer404AndWriteNothing_When_TheCaseIsInAnotherProjectOfTheCompany()
    {
        var response = await Api.Cases(lead).QuarantineRawAsync(Crew.Banking, world.LockedCase, QuarantineWithReason, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "the project gate is not the case gate");
        Assert.That(await CaseWrites.QuarantinedAsync(Crew.Acme, world.LockedCase, Cancellation), Is.Not.True);
    }

    [Test]
    public async Task Gate_Should_Answer404_When_TheCaseBelongsToAnotherCompany()
    {
        var response = await Api.Cases(lead).QuarantineRawAsync(Crew.UmbraBanking, world.UmbraCase, QuarantineWithReason, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "not a 403");
    }

    [Test]
    public async Task Gate_Should_Answer401_When_NoTokenIsSent()
    {
        var response = await Api.Cases(string.Empty).QuarantineRawAsync(Crew.Banking, world.Flaky, QuarantineWithReason, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Body_Should_Answer400NamingTheReason_When_AQuarantineHasNoReason()
    {
        var response = await Api.Cases(lead).QuarantineRawAsync(Crew.Banking, world.Flaky, "{\"quarantined\": true}", Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(ApiClient.Body(response), Does.Contain("reason"));
            Assert.That(await CaseWrites.QuarantinedAsync(Crew.Acme, world.Flaky, Cancellation), Is.Not.True);
        });
    }

    [Test]
    public async Task Body_Should_Answer400_When_TheReasonIsOnlyWhitespace()
    {
        var response = await Api.Cases(lead).QuarantineRawAsync(Crew.Banking, world.Flaky, "{\"quarantined\": true, \"reason\": \"   \"}", Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), "otherwise the constraint is satisfied by a space bar: " + response.Content);
    }

    [Test]
    public async Task Body_Should_Answer400AndKeepTheDecision_When_TheQuarantinedFieldIsAbsent()
    {
        await Api.Cases(lead).QuarantineAsync(Crew.Banking, world.Flaky3, "{\"quarantined\": true, \"reason\": \"Flaky under load\"}", HttpStatusCode.OK, Cancellation);

        var response = await Api.Cases(lead).QuarantineRawAsync(Crew.Banking, world.Flaky3, "{\"reason\": \"just updating the note\"}", Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), "an absent state is never a silent release: " + response.Content);
        Assert.That(await CaseWrites.QuarantinedAsync(Crew.Acme, world.Flaky3, Cancellation), Is.True, "and the decision is still recorded");
    }

    [Test]
    public async Task Body_Should_Answer200_When_AReleaseCarriesNoReason()
    {
        await Api.Cases(lead).QuarantineAsync(Crew.Banking, world.Flaky3, "{\"quarantined\": true, \"reason\": \"Flaky under load\"}", HttpStatusCode.OK, Cancellation);

        var response = await Api.Cases(lead).QuarantineRawAsync(Crew.Banking, world.Flaky3, "{\"quarantined\": false}", Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), "releasing is not the exception that needs justifying: " + response.Content);
    }

    [Test]
    public async Task State_Should_Answer200AndWriteNoRow_When_ACaseThatWasNeverQuarantinedIsReleased()
    {
        var flake = await Api.Cases(lead).QuarantineAsync(Crew.Banking, world.Flaky, "{\"quarantined\": false}", HttpStatusCode.OK, Cancellation);

        Assert.That(flake.Quarantined, Is.False);
        Assert.That(await CaseWrites.QuarantinedAsync(Crew.Acme, world.Flaky, Cancellation), Is.Null, "a row whose every column is a default is a claim the recompute has not made");
    }

    [Test]
    public async Task State_Should_Answer200WithTheNewestReason_When_ACaseIsQuarantinedTwice()
    {
        await Api.Cases(lead).QuarantineAsync(Crew.Banking, world.Flaky, "{\"quarantined\": true, \"reason\": \"first\"}", HttpStatusCode.OK, Cancellation);

        var again = await Api.Cases(lead).QuarantineAsync(
            Crew.Banking, world.Flaky, "{\"quarantined\": true, \"reason\": \"second, more precise\"}", HttpStatusCode.OK, Cancellation);

        Assert.That(again.QuarantineReason, Is.EqualTo("second, more precise"), "the newest reason wins: this is how somebody corrects a hasty one");
    }

    [Test]
    public async Task State_Should_ClearAllFourAuthoredColumns_When_AQuarantinedCaseIsReleased()
    {
        await Api.Cases(lead).QuarantineAsync(Crew.Banking, world.Flaky, "{\"quarantined\": true, \"reason\": \"Flaky on Firefox\"}", HttpStatusCode.OK, Cancellation);

        var released = await Api.Cases(lead).QuarantineAsync(Crew.Banking, world.Flaky, "{\"quarantined\": false}", HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(released.Quarantined, Is.False);
            Assert.That(released.QuarantineReason, Is.Null);
            Assert.That(released.QuarantinedBy, Is.Null);
            Assert.That(released.QuarantinedAt, Is.Null);
        });
    }

    [Test]
    public async Task State_Should_ReportNullAndZero_When_ACaseTheRecomputeNeverScoredIsQuarantined()
    {
        var flake = await Api.Cases(lead).QuarantineAsync(
            Crew.Banking, world.Flaky, "{\"quarantined\": true, \"reason\": \"Flaky on Firefox\"}", HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(flake.FlakeScore, Is.Null, "null is 'we cannot say'; 0 would be 'evidently stable'");
            Assert.That(flake.Executions, Is.Zero);
        });
    }

    [Test]
    public async Task State_Should_AuditTheDecisionAndTheRelease_When_ACaseIsQuarantinedAndReleased()
    {
        await Api.Cases(lead).QuarantineAsync(Crew.Banking, world.Flaky, "{\"quarantined\": true, \"reason\": \"Flaky on Firefox\"}", HttpStatusCode.OK, Cancellation);
        await Api.Cases(lead).QuarantineAsync(Crew.Banking, world.Flaky, "{\"quarantined\": false}", HttpStatusCode.OK, Cancellation);

        var audit = await CaseWrites.AuditRowsAsync(Crew.Acme, Cancellation);

        Assert.That(
            audit.Select(row => row.Action).Reverse(),
            Is.EqualTo(new[] { "case.quarantined", "case.quarantine_released" }),
            "case_flake keeps only the current reason, so the record of why a test was excluded lives here");
    }
}

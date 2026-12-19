using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Repository;

public sealed partial class SuiteWriteEndpointTests
{
    [Test]
    public async Task Ladder_Should_LetAnEngineerSubmitADraft_When_SubmittingNeedsOnlyEditRights()
    {
        var moved = await engineerSuites.SetStatusAsync(
            banking, drafted, new SuiteStatusInput(LifecycleStatus.IN_REVIEW), HttpStatusCode.OK, Cancellation);

        var audit = await SuiteRows.AuditChangesAsync(acme, Cancellation);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(moved.LifecycleStatus, Is.EqualTo(LifecycleStatus.IN_REVIEW));
            Assert.That(await SuiteRows.StatusAsync(acme, drafted, Cancellation), Is.EqualTo("IN_REVIEW"));
            Assert.That(audit, Does.ContainKey("suite.submitted"));
        });
    }

    [Test]
    public async Task Ladder_Should_LetAnEngineerWithdraw_When_NobodyHadSignedAnythingOff()
    {
        await engineerSuites.SetStatusAsync(
            banking, reviewing, new SuiteStatusInput(LifecycleStatus.DRAFT), HttpStatusCode.OK, Cancellation);

        var audit = await SuiteRows.AuditChangesAsync(acme, Cancellation);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await SuiteRows.StatusAsync(acme, reviewing, Cancellation), Is.EqualTo("DRAFT"));
            Assert.That(audit, Does.ContainKey("suite.withdrawn"));
        });
    }

    [Test]
    public async Task Ladder_Should_RefuseAnEngineersApproval_When_SuiteApproveIsTheLeads()
    {
        var refused = await engineerSuites.SetStatusRawAsync(
            banking, reviewing, new SuiteStatusInput(LifecycleStatus.APPROVED), Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), refused.Content);
        Assert.That(await SuiteRows.StatusAsync(acme, reviewing, Cancellation), Is.EqualTo("IN_REVIEW"));
    }

    [Test]
    public async Task Ladder_Should_LetALeadApprove_When_TheSuiteIsInReview()
    {
        await leadSuites.SetStatusAsync(
            banking, reviewing, new SuiteStatusInput(LifecycleStatus.APPROVED), HttpStatusCode.OK, Cancellation);

        var audit = await SuiteRows.AuditChangesAsync(acme, Cancellation);
        Assert.That(await SuiteRows.StatusAsync(acme, reviewing, Cancellation), Is.EqualTo("APPROVED"));
        Assert.That(audit, Does.ContainKey("suite.approved"));
        Assert.That(audit["suite.approved"], Does.Contain("TS-95").And.Contain("IN_REVIEW").And.Contain("APPROVED"));
    }

    [Test]
    public async Task Ladder_Should_RefuseAnEngineerTakingAnApprovalBack_When_TheyAskForDraft()
    {
        var refused = await engineerSuites.SetStatusRawAsync(
            banking, signedOff, new SuiteStatusInput(LifecycleStatus.DRAFT), Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), "DRAFT is not approval-shaped, yet the move unmakes a lead's sign-off");
        Assert.That(await SuiteRows.StatusAsync(acme, signedOff, Cancellation), Is.EqualTo("APPROVED"));
    }

    [Test]
    public async Task Ladder_Should_RecordAnUnapproval_When_ALeadTakesAnApprovalBack()
    {
        await leadSuites.SetStatusAsync(
            banking, signedOff, new SuiteStatusInput(LifecycleStatus.DRAFT), HttpStatusCode.OK, Cancellation);

        var audit = await SuiteRows.AuditChangesAsync(acme, Cancellation);
        Assert.That(audit, Does.ContainKey("suite.unapproved"));
        Assert.That(audit, Does.Not.ContainKey("suite.withdrawn"));
    }

    [Test]
    public async Task Ladder_Should_LetAnEngineerDeprecateADraft_When_SuiteManageIsTheStructureKey()
    {
        await engineerSuites.SetStatusAsync(
            banking, drafted, new SuiteStatusInput(LifecycleStatus.DEPRECATED), HttpStatusCode.OK, Cancellation);

        Assert.That(await SuiteRows.StatusAsync(acme, drafted, Cancellation), Is.EqualTo("DEPRECATED"));
    }

    [Test]
    public async Task Ladder_Should_RefuseAnEngineerDeprecatingAnApprovedSuite_When_ItEndsASignOff()
    {
        var refused = await engineerSuites.SetStatusRawAsync(
            banking, signedOff, new SuiteStatusInput(LifecycleStatus.DEPRECATED), Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), refused.Content);
        Assert.That(await SuiteRows.StatusAsync(acme, signedOff, Cancellation), Is.EqualTo("APPROVED"));
    }

    [Test]
    public async Task Ladder_Should_BringARetiredSuiteBackAsADraft_When_AnEngineerRevivesIt()
    {
        await engineerSuites.SetStatusAsync(
            banking, retired, new SuiteStatusInput(LifecycleStatus.DRAFT), HttpStatusCode.OK, Cancellation);

        Assert.That(await SuiteRows.StatusAsync(acme, retired, Cancellation), Is.EqualTo("DRAFT"));
    }

    [Test]
    public async Task Ladder_Should_RefuseApprovalOfADraft_When_ApprovalIsReachableOnlyFromReview()
    {
        var refused = await leadSuites.SetStatusRawAsync(
            banking, drafted, new SuiteStatusInput(LifecycleStatus.APPROVED), Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), refused.Content);
        Assert.That(ApiClient.Deserialize<Problem>(refused).Detail, Does.Contain("reviewed").And.Contain("suite"));
        Assert.That(await SuiteRows.StatusAsync(acme, drafted, Cancellation), Is.EqualTo("DRAFT"));
    }

    [Test]
    public async Task Ladder_Should_RefuseReviewOfAnApprovedSuite_When_ItMustLoseItsApprovalFirst()
    {
        var refused = await leadSuites.SetStatusRawAsync(
            banking, signedOff, new SuiteStatusInput(LifecycleStatus.IN_REVIEW), Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), refused.Content);
        Assert.That(ApiClient.Deserialize<Problem>(refused).Detail, Does.Contain("draft"));
        Assert.That(await SuiteRows.StatusAsync(acme, signedOff, Cancellation), Is.EqualTo("APPROVED"));
    }

    [Test]
    public async Task Ladder_Should_RefuseApprovalOfARetiredSuiteAndRecordTheRevival_When_ItComesBackAsADraft()
    {
        var refused = await leadSuites.SetStatusRawAsync(
            banking, retired, new SuiteStatusInput(LifecycleStatus.APPROVED), Cancellation);

        await leadSuites.SetStatusAsync(
            banking, retired, new SuiteStatusInput(LifecycleStatus.DRAFT), HttpStatusCode.OK, Cancellation);

        var audit = await SuiteRows.AuditChangesAsync(acme, Cancellation);
        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), refused.Content);
        Assert.That(ApiClient.Deserialize<Problem>(refused).Detail, Does.Contain("deprecated"));
        Assert.That(audit, Does.ContainKey("suite.revived"));
    }

    [Test]
    public async Task Ladder_Should_WriteNothingAtAll_When_TheSuiteAlreadyHasTheStatus()
    {
        var moved = await leadSuites.SetStatusAsync(
            banking, signedOff, new SuiteStatusInput(LifecycleStatus.APPROVED), HttpStatusCode.OK, Cancellation);

        var audit = await SuiteRows.AuditChangesAsync(acme, Cancellation);
        Assert.That(moved.LifecycleStatus, Is.EqualTo(LifecycleStatus.APPROVED));
        Assert.That(audit, Is.Empty, "a repeated click must not bury the change that actually happened");
    }

    [Test]
    public async Task Ladder_Should_WriteNoVersionRow_When_ASuiteIsApproved()
    {
        await leadSuites.SetStatusAsync(
            banking, reviewing, new SuiteStatusInput(LifecycleStatus.APPROVED), HttpStatusCode.OK, Cancellation);

        Assert.That(
            await SuiteRows.VersionNumbersAsync(acme, reviewing, Cancellation),
            Is.Empty,
            "a version is composition, not a verdict");
    }

    [Test]
    public async Task Ladder_Should_AnswerAFieldError_When_TheStatusIsNotAStatus()
    {
        var refused = await leadSuites.SetStatusRawAsync(banking, drafted, "SIGNED", Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        Assert.That(ApiClient.ErrorFields(refused), Does.Contain("status"));
    }

    [Test]
    public async Task Ladder_Should_RefuseAViewerBeforeNamingTheVocabulary_When_TheStatusIsUnknown()
    {
        var refused = await viewerSuites.SetStatusRawAsync(banking, drafted, "SIGNED", Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), "the gate runs first, so the caller learns nothing of what the ladder accepts");
    }

    [Test]
    public async Task Ladder_Should_AnswerNotFoundAndMoveNothing_When_AnotherCompanysMemberAsks()
    {
        var refused = await Api.Suites(outsider).SetStatusRawAsync(
            banking, drafted, new SuiteStatusInput(LifecycleStatus.IN_REVIEW), Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "the id is not theirs to confirm");
        Assert.That(await SuiteRows.StatusAsync(acme, drafted, Cancellation), Is.EqualTo("DRAFT"));
    }

    [Test]
    public async Task Ladder_Should_AnswerNotFoundAndMoveNothing_When_TheSuiteIsInAnotherProjectOfTheCompany()
    {
        var refused = await leadSuites.SetStatusRawAsync(
            banking, lockedSuite, new SuiteStatusInput(LifecycleStatus.IN_REVIEW), Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), refused.Content);
        Assert.That(await SuiteRows.StatusAsync(acme, lockedSuite, Cancellation), Is.EqualTo("DRAFT"));
    }
}

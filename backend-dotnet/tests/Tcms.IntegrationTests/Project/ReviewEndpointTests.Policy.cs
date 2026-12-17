using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Dtos;

namespace Tcms.IntegrationTests.Project;

/// <summary>
/// The project's §6g policy at work on the ladders: the opt-in, author-cannot-approve-own-work, the peer minimum
/// counted from the trail and pinned at submission, and the edit-after-approval mode.
/// </summary>
public sealed partial class ReviewEndpointTests
{
    private static readonly ReviewSettingsDto PlansReReviewed =
        new() { ReviewEnabledPlan = true, AuthorMayApproveOwnWork = true, EditAfterApproval = "RE_REVIEW" };

    [Test]
    [Category(Awaits028)]
    public async Task OptIn_Should_OpenNoReview_When_ReviewIsOffAndAPlanIsSubmitted()
    {
        await Api.Projects(lead).UpdateSettingsAsync(acmeBanking, new ReviewSettingsDto(), HttpStatusCode.OK, Cancellation);
        var plan = await Banking.PlanAsync(lead, "Release with review off");

        await Banking.MovePlanAsync(lead, plan, PlanStatusInputStatus.IN_REVIEW);

        Assert.That(await Banking.ReviewsOfAsync(lead, ReviewSubjectType.PLAN, plan), Is.Empty, "review is off for plans, so no record is kept");
    }

    [Test]
    [Category(Awaits028)]
    public async Task OptIn_Should_StillMoveTheStatus_When_ReviewIsOff()
    {
        await Api.Projects(lead).UpdateSettingsAsync(acmeBanking, new ReviewSettingsDto(), HttpStatusCode.OK, Cancellation);
        var plan = await Banking.PlanAsync(lead, "Release, ladder only");

        var submitted = await Banking.MovePlanAsync(lead, plan, PlanStatusInputStatus.IN_REVIEW);
        var approved = await Banking.MovePlanAsync(lead, plan, PlanStatusInputStatus.APPROVED);

        Assert.Multiple(() =>
        {
            Assert.That(submitted.Status, Is.EqualTo(TestPlanSummaryStatus.IN_REVIEW), "off is the default: the ladder is not the apparatus");
            Assert.That(approved.Status, Is.EqualTo(TestPlanSummaryStatus.APPROVED));
        });
    }

    [Test]
    [Category(Awaits028)]
    public async Task OptIn_Should_LeaveAnOpenReviewOpen_When_ReviewIsSwitchedOff()
    {
        var plan = await Banking.PlanAsync(lead, "Release, mid-flight");
        await Banking.MovePlanAsync(lead, plan, PlanStatusInputStatus.IN_REVIEW);
        var before = await Banking.OnlyReviewAsync(lead, ReviewSubjectType.PLAN, plan);

        await Api.Projects(lead).UpdateSettingsAsync(acmeBanking, new ReviewSettingsDto(), HttpStatusCode.OK, Cancellation);

        var after = await Banking.OnlyReviewAsync(lead, ReviewSubjectType.PLAN, plan);
        Assert.Multiple(() =>
        {
            Assert.That(before.State, Is.EqualTo(ReviewState.IN_REVIEW));
            Assert.That(after.State, Is.EqualTo(ReviewState.IN_REVIEW), "the guard covers only the opening arm");
        });
    }

    [Test]
    [Category(Awaits027)]
    [Category(Awaits028)]
    public async Task OptIn_Should_RecordOnlyTheEnabledType_When_OnlyPlansAreReviewed()
    {
        await Api.Projects(lead).UpdateSettingsAsync(acmeBanking, new ReviewSettingsDto { ReviewEnabledPlan = true }, HttpStatusCode.OK, Cancellation);
        var plan = await Banking.PlanAsync(lead, "Release, plans reviewed");

        await Banking.MovePlanAsync(lead, plan, PlanStatusInputStatus.IN_REVIEW);
        await Banking.MoveSuiteAsync(lead, payments, LifecycleStatus.IN_REVIEW);

        var planReviews = await Banking.ReviewsOfAsync(lead, ReviewSubjectType.PLAN, plan);
        var suiteReviews = await Banking.ReviewsOfAsync(lead, ReviewSubjectType.SUITE, payments);
        Assert.Multiple(() =>
        {
            Assert.That(planReviews, Has.Count.EqualTo(1));
            Assert.That(suiteReviews, Is.Empty, "suites are not reviewed in this project");
        });
    }

    [Test]
    [Category(Awaits028)]
    public async Task AuthorCannotApprove_Should_Refuse409AndLeaveTheReview_When_TheSubmitterApproves()
    {
        await Seed.ReviewSettingsAsync(acme, acmeBanking, 0, false, Cancellation);
        var plan = await Banking.PlanAsync(lead, "Release, self-approved");
        await Banking.MovePlanAsync(lead, plan, PlanStatusInputStatus.IN_REVIEW);

        var response = await Banking.AttemptPlanMoveAsync(lead, plan, PlanStatusInputStatus.APPROVED);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), $"the permission IS held; the policy refuses: {response.Content}");
        var review = await Banking.OnlyReviewAsync(lead, ReviewSubjectType.PLAN, plan);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.Deserialize<Problem>(response).Detail, Does.Contain("somebody else"));
            Assert.That(review.State, Is.EqualTo(ReviewState.IN_REVIEW), "the refusal happens before anything is written");
        });
    }

    [Test]
    [Category(Awaits028)]
    public async Task AuthorCannotApprove_Should_LetADifferentPersonApprove_When_TheRuleIsOn()
    {
        await Seed.ReviewSettingsAsync(acme, acmeBanking, 0, false, Cancellation);
        var plan = await Banking.PlanAsync(lead, "Release, peer approved");
        await Banking.MovePlanAsync(engineer, plan, PlanStatusInputStatus.IN_REVIEW);

        await Banking.MovePlanAsync(lead, plan, PlanStatusInputStatus.APPROVED);

        Assert.That((await Banking.OnlyReviewAsync(lead, ReviewSubjectType.PLAN, plan)).State, Is.EqualTo(ReviewState.APPROVED));
    }

    [Test]
    [Category(Awaits028)]
    public async Task AuthorCannotApprove_Should_LetTheSubmitterApprove_When_TheRuleIsOff()
    {
        var plan = await Banking.PlanAsync(lead, "Release, small team");
        await Banking.MovePlanAsync(lead, plan, PlanStatusInputStatus.IN_REVIEW);

        var response = await Banking.AttemptPlanMoveAsync(lead, plan, PlanStatusInputStatus.APPROVED);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"a setting, not a law: {response.Content}");
    }

    [Test]
    [Category(Awaits028)]
    public async Task PeerMinimum_Should_RefuseApprovalUntilMet_When_OnePeerIsRequired()
    {
        await Seed.ReviewSettingsAsync(acme, acmeBanking, 1, true, Cancellation);
        var plan = await Banking.PlanAsync(lead, "Release, needs a peer");
        await Banking.MovePlanAsync(lead, plan, PlanStatusInputStatus.IN_REVIEW);
        var review = (await Banking.OnlyReviewAsync(lead, ReviewSubjectType.PLAN, plan)).Id;

        var refused = await Banking.AttemptPlanMoveAsync(lead, plan, PlanStatusInputStatus.APPROVED);
        await Api.Reviews(engineer).ParticipateAsync(acmeBanking, review, new ReviewVerdictDto { Verdict = "LGTM" }, HttpStatusCode.Created, Cancellation);
        var approved = await Banking.AttemptPlanMoveAsync(lead, plan, PlanStatusInputStatus.APPROVED);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), refused.Content);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.Deserialize<Problem>(refused).Detail, Does.Contain("1 peer review"));
            Assert.That(ApiClient.Deserialize<Problem>(refused).Detail, Does.Contain("has 0"));
            Assert.That(approved.StatusCode, Is.EqualTo(HttpStatusCode.OK), approved.Content);
        });
    }

    [Test]
    [Category(Awaits028)]
    public async Task PeerMinimum_Should_NotCountTheSubmittersOwnLgtm_When_ThePeerMinimumIsChecked()
    {
        await Seed.ReviewSettingsAsync(acme, acmeBanking, 1, true, Cancellation);
        var plan = await Banking.PlanAsync(lead, "Release, self LGTM");
        await Banking.MovePlanAsync(lead, plan, PlanStatusInputStatus.IN_REVIEW);
        var review = (await Banking.OnlyReviewAsync(lead, ReviewSubjectType.PLAN, plan)).Id;
        await Api.Reviews(lead).ParticipateAsync(acmeBanking, review, new ReviewVerdictDto { Verdict = "LGTM" }, HttpStatusCode.Created, Cancellation);

        var response = await Banking.AttemptPlanMoveAsync(lead, plan, PlanStatusInputStatus.APPROVED);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), $"a review by the person who asked is not a second opinion: {response.Content}");
        Assert.That(ApiClient.Deserialize<Problem>(response).Detail, Does.Contain("has 0"));
    }

    [Test]
    [Category(Awaits028)]
    public async Task PeerMinimum_Should_StopCountingAPeer_When_TheirLatestVerdictRequestsChanges()
    {
        await Seed.ReviewSettingsAsync(acme, acmeBanking, 1, true, Cancellation);
        var plan = await Banking.PlanAsync(lead, "Release, changed mind");
        await Banking.MovePlanAsync(lead, plan, PlanStatusInputStatus.IN_REVIEW);
        var review = (await Banking.OnlyReviewAsync(lead, ReviewSubjectType.PLAN, plan)).Id;
        await Api.Reviews(engineer).ParticipateAsync(acmeBanking, review, new ReviewVerdictDto { Verdict = "LGTM" }, HttpStatusCode.Created, Cancellation);
        await Api.Reviews(engineer).ParticipateAsync(
            acmeBanking, review, new ReviewVerdictDto { Verdict = "CHANGES_REQUESTED" }, HttpStatusCode.Created, Cancellation);

        var response = await Banking.AttemptPlanMoveAsync(lead, plan, PlanStatusInputStatus.APPROVED);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), $"the LATEST verdict is what counts: {response.Content}");
    }

    [Test]
    [Category(Awaits028)]
    public async Task PeerMinimum_Should_GovernByThePinnedCount_When_TheMinimumIsRaisedMidReview()
    {
        var plan = await Banking.PlanAsync(lead, "Release, bar raised later");
        await Banking.MovePlanAsync(lead, plan, PlanStatusInputStatus.IN_REVIEW);
        await Seed.ReviewSettingsAsync(acme, acmeBanking, 5, true, Cancellation);

        var response = await Banking.AttemptPlanMoveAsync(lead, plan, PlanStatusInputStatus.APPROVED);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"the new setting governs the NEXT review: {response.Content}");
    }

    [Test]
    [Category(Awaits028)]
    public async Task EditAfterApproval_Should_LeaveThePlanApproved_When_ItIsRetained()
    {
        var plan = await Banking.ApprovedPlanAsync(lead, "Release, retained");

        await Banking.RenamePlanAsync(lead, plan, "Release, retained (typo fixed)");

        Assert.That(await ReviewRows.PlanStatusAsync(acme, plan, Cancellation), Is.EqualTo("APPROVED"));
    }

    [Test]
    [Category(Awaits028)]
    public async Task EditAfterApproval_Should_ReturnThePlanToDraftAndKeepTheReview_When_ReReviewIsSet()
    {
        var plan = await Banking.ApprovedPlanAsync(lead, "Release, re-reviewed");
        await Api.Projects(lead).UpdateSettingsAsync(acmeBanking, PlansReReviewed, HttpStatusCode.OK, Cancellation);

        await Banking.RenamePlanAsync(lead, plan, "Release, re-reviewed (edited)");

        var status = await ReviewRows.PlanStatusAsync(acme, plan, Cancellation);
        var review = await Banking.OnlyReviewAsync(lead, ReviewSubjectType.PLAN, plan);
        Assert.Multiple(() =>
        {
            Assert.That(status, Is.EqualTo("DRAFT"));
            Assert.That(review.State, Is.EqualTo(ReviewState.APPROVED), "rescinding an approval does not rewrite the review that granted it");
        });
    }

    [Test]
    [Category(Awaits028)]
    public async Task EditAfterApproval_Should_DemoteThePlan_When_AnEngineerWithEditRightsOnlyEditsIt()
    {
        var plan = await Banking.ApprovedPlanAsync(lead, "Release, engineer edits");
        await Api.Projects(lead).UpdateSettingsAsync(acmeBanking, PlansReReviewed, HttpStatusCode.OK, Cancellation);

        await Banking.RenamePlanAsync(engineer, plan, "Release, engineer edited");

        Assert.That(await ReviewRows.PlanStatusAsync(acme, plan, Cancellation), Is.EqualTo("DRAFT"), "the demotion does not cost plan:approve");
    }

    [Test]
    [Category(Awaits028)]
    public async Task EditAfterApproval_Should_NotFire_When_ReviewIsOffForPlans()
    {
        var plan = await Banking.ApprovedPlanAsync(lead, "Release, review off later");
        await Api.Projects(lead).UpdateSettingsAsync(
            acmeBanking, new ReviewSettingsDto { EditAfterApproval = "RE_REVIEW" }, HttpStatusCode.OK, Cancellation);

        await Banking.RenamePlanAsync(lead, plan, "Release, review off later (edited)");

        Assert.That(await ReviewRows.PlanStatusAsync(acme, plan, Cancellation), Is.EqualTo("APPROVED"), "a review setting does not outlive the opt-out");
    }
}

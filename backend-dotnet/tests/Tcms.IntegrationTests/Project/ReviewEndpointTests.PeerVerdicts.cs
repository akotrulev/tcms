using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Dtos;

namespace Tcms.IntegrationTests.Project;

/// <summary>Peer verdicts — advisory, and only advisory: they accumulate on a review without moving it.</summary>
public sealed partial class ReviewEndpointTests
{
    [Test]
    [Category(Awaits028)]
    public async Task PeerVerdicts_Should_AnswerTheWholeTrail_When_AnEngineerRecordsLgtm()
    {
        var review = await Banking.OpenPlanReviewAsync(lead);

        var trail = await Api.Reviews(engineer).ParticipateAsync(
            acmeBanking, review, new ReviewVerdictDto { Verdict = "LGTM", Comment = "Scope looks right to me" }, HttpStatusCode.Created, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(trail.Participations[0].Kind, Is.EqualTo(ReviewParticipationKind.PEER_REVIEW), "this endpoint has no path to APPROVAL");
            Assert.That(trail.Participations[0].Verdict, Is.EqualTo(ReviewVerdict.LGTM));
            Assert.That(trail.Participations[0].Comment, Is.EqualTo("Scope looks right to me"));
            Assert.That(trail.State, Is.EqualTo(ReviewState.IN_REVIEW), "a peer verdict accumulates WITHOUT moving the item (§6g)");
        });
    }

    [Test]
    [Category(Awaits028)]
    public async Task PeerVerdicts_Should_LeaveThePlanInReview_When_ChangesAreRequested()
    {
        var plan = await Banking.PlanAsync(lead, "Release 5.1");
        await Banking.MovePlanAsync(lead, plan, PlanStatusInputStatus.IN_REVIEW);
        var review = (await Banking.OnlyReviewAsync(lead, ReviewSubjectType.PLAN, plan)).Id;

        await Api.Reviews(engineer).ParticipateAsync(
            acmeBanking, review, new ReviewVerdictDto { Verdict = "CHANGES_REQUESTED", Comment = "Add the migration suite" }, HttpStatusCode.Created, Cancellation);

        var status = await ReviewRows.PlanStatusAsync(acme, plan, Cancellation);
        var after = await Banking.OnlyReviewAsync(lead, ReviewSubjectType.PLAN, plan);
        Assert.Multiple(() =>
        {
            Assert.That(status, Is.EqualTo("IN_REVIEW"));
            Assert.That(after.State, Is.EqualTo(ReviewState.IN_REVIEW));
        });
    }

    [TestCase("APPROVED")]
    [TestCase("REJECTED")]
    [Category(Awaits028)]
    public async Task PeerVerdicts_Should_RefuseTheVerdictAndWriteNothing_When_ItIsTheLaddersSignOff(string verdict)
    {
        var review = await Banking.OpenPlanReviewAsync(lead);

        var response = await Api.Reviews(engineer).ParticipateRawAsync(acmeBanking, review, new ReviewVerdictDto { Verdict = verdict }, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        var written = await ReviewRows.ParticipationCountAsync(acme, review, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.ErrorFields(response), Does.Contain("verdict"), "the sign-off is the ladder's, not this endpoint's");
            Assert.That(written, Is.Zero, "a refused verdict must write nothing");
        });
    }

    [Test]
    [Category(Awaits028)]
    public async Task PeerVerdicts_Should_Refuse403WithoutNamingTheKey_When_AViewerRecordsOne()
    {
        var review = await Banking.OpenPlanReviewAsync(lead);

        var response = await Api.Reviews(viewer).ParticipateRawAsync(acmeBanking, review, new ReviewVerdictDto { Verdict = "LGTM" }, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), $"the Viewer can see this project and this review: {response.Content}");
        var written = await ReviewRows.ParticipationCountAsync(acme, review, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.Deserialize<Problem>(response).Detail, Does.Not.Contain("plan:review"), "detail never names the key");
            Assert.That(written, Is.Zero);
        });
    }

    [Test]
    [Category(Awaits028)]
    public async Task PeerVerdicts_Should_KeepBothInOrder_When_OnePersonChangesTheirMind()
    {
        var review = await Banking.OpenPlanReviewAsync(lead);
        await Api.Reviews(engineer).ParticipateAsync(
            acmeBanking, review, new ReviewVerdictDto { Verdict = "CHANGES_REQUESTED", Comment = "Missing the payments suite" }, HttpStatusCode.Created, Cancellation);

        var trail = await Api.Reviews(engineer).ParticipateAsync(
            acmeBanking, review, new ReviewVerdictDto { Verdict = "LGTM", Comment = "Fixed, thanks" }, HttpStatusCode.Created, Cancellation);

        Assert.That(
            trail.Participations.Select(row => row.Verdict),
            Is.EqualTo(new[] { ReviewVerdict.CHANGES_REQUESTED, ReviewVerdict.LGTM }),
            "oldest first — the request for changes before the LGTM answering it");
    }

    [Test]
    [Category(Awaits028)]
    public async Task PeerVerdicts_Should_Refuse409_When_TheReviewHasClosed()
    {
        var plan = await Banking.PlanAsync(lead, "Release 5.2");
        await Banking.MovePlanAsync(lead, plan, PlanStatusInputStatus.IN_REVIEW);
        var review = (await Banking.OnlyReviewAsync(lead, ReviewSubjectType.PLAN, plan)).Id;
        await Banking.MovePlanAsync(lead, plan, PlanStatusInputStatus.APPROVED);

        var response = await Api.Reviews(engineer).ParticipateRawAsync(acmeBanking, review, new ReviewVerdictDto { Verdict = "LGTM" }, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), $"nothing is malformed — the review has ended: {response.Content}");
        Assert.That(await ReviewRows.ParticipationCountAsync(acme, review, Cancellation), Is.EqualTo(1), "only the approval's own APPROVAL row");
    }

    [Test]
    [Category(Awaits028)]
    public async Task PeerVerdicts_Should_StoreNoComment_When_TheCommentIsBlank()
    {
        var review = await Banking.OpenPlanReviewAsync(lead);

        var trail = await Api.Reviews(engineer).ParticipateAsync(
            acmeBanking, review, new ReviewVerdictDto { Verdict = "LGTM", Comment = "   " }, HttpStatusCode.Created, Cancellation);

        Assert.That(trail.Participations[0].Comment, Is.Null, "no comment, not an empty one");
    }
}

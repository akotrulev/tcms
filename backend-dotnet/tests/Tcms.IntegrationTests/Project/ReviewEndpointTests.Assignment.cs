using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Dtos;

namespace Tcms.IntegrationTests.Project;

/// <summary>Assignment — who was asked, the fact the record was missing, and the four things the request refuses.</summary>
public sealed partial class ReviewEndpointTests
{
    [Test]
    [Category(Awaits028)]
    public async Task Assignment_Should_NameBothPeople_When_ALeadAsksAnEngineer()
    {
        var review = await Banking.OpenPlanReviewAsync(lead);

        var asked = await Api.Reviews(lead).AssignAsync(acmeBanking, review, new ReviewAssignmentInput(null, engineerId), HttpStatusCode.Created, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(asked.Assignees[0].User?.Id, Is.EqualTo(engineerId));
            Assert.That(asked.Assignees[0].Team, Is.Null, "exactly one of the two is populated");
            Assert.That(asked.Assignees[0].AssignedBy?.Id, Is.EqualTo(leadId));
            Assert.That(asked.Participations, Is.Empty, "asked is not the same fact as spoke");
        });
    }

    [Test]
    [Category(Awaits028)]
    public async Task Assignment_Should_NotExpandItsMembers_When_ATeamIsAsked()
    {
        var review = await Banking.OpenPlanReviewAsync(lead);

        var response = await Api.Reviews(lead).AssignRawAsync(acmeBanking, review, new ReviewAssignmentInput(acmeQaTeam, null), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
        var asked = ApiClient.Deserialize<Review>(response);
        Assert.Multiple(() =>
        {
            Assert.That(asked.Assignees[0].Team?.Name, Is.EqualTo("QA"));
            Assert.That(asked.Assignees[0].User, Is.Null);
            Assert.That(new ServedJson(response.Content!).NamesOfFirst("assignees", "team"), Does.Not.Contain("members"), "any member may action it (§6g)");
        });
    }

    [Test]
    [Category(Awaits028)]
    public async Task Assignment_Should_LetAnEngineerAskAViewer_When_TheEngineerHoldsReviewNotApprove()
    {
        var review = await Banking.OpenPlanReviewAsync(lead);

        var asked = await Api.Reviews(engineer).AssignAsync(acmeBanking, review, new ReviewAssignmentInput(null, viewerId), HttpStatusCode.Created, Cancellation);

        Assert.That(asked.Assignees[0].User?.Id, Is.EqualTo(viewerId), "a Viewer holds project:read, which is the bar");
    }

    [Test]
    [Category(Awaits028)]
    public async Task Assignment_Should_Refuse403AndWriteNothing_When_AViewerAsks()
    {
        var review = await Banking.OpenPlanReviewAsync(lead);

        var response = await Api.Reviews(viewer).AssignRawAsync(acmeBanking, review, new ReviewAssignmentInput(null, engineerId), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), $"the bottom tier does not fill other people's queues: {response.Content}");
        var stored = await ReviewRows.AssignmentCountAsync(acme, review, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.Deserialize<Problem>(response).Detail, Does.Not.Contain("plan:review"));
            Assert.That(stored, Is.Zero);
        });
    }

    [Test]
    [Category(Awaits028)]
    public async Task Assignment_Should_KeepTheOriginalAsker_When_SomebodyAlreadyAskedIsAskedAgain()
    {
        var review = await Banking.OpenPlanReviewAsync(lead);
        var first = await Api.Reviews(lead).AssignAsync(acmeBanking, review, new ReviewAssignmentInput(null, engineerId), HttpStatusCode.Created, Cancellation);

        var again = await Api.Reviews(engineer).AssignAsync(acmeBanking, review, new ReviewAssignmentInput(null, engineerId), HttpStatusCode.Created, Cancellation);

        var stored = await ReviewRows.AssignmentCountAsync(acme, review, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(stored, Is.EqualTo(1));
            Assert.That(again.Assignees[0].AssignedBy?.Id, Is.EqualTo(leadId), "re-stamping would name the second person to agree");
            Assert.That(again.Assignees[0].AssignedAt, Is.EqualTo(first.Assignees[0].AssignedAt));
        });
    }

    [Test]
    [Category(Awaits028)]
    public async Task Assignment_Should_RecordOneOccurrence_When_TheSameReviewerIsAskedTwice()
    {
        var review = await Banking.OpenPlanReviewAsync(lead);
        await Api.Reviews(lead).AssignAsync(acmeBanking, review, new ReviewAssignmentInput(null, engineerId), HttpStatusCode.Created, Cancellation);

        await Api.Reviews(engineer).AssignAsync(acmeBanking, review, new ReviewAssignmentInput(null, engineerId), HttpStatusCode.Created, Cancellation);

        Assert.That(
            await ReviewRows.OccurrenceCountAsync(acme, review, "review.requested", Cancellation),
            Is.EqualTo(1),
            "no second row, so no second announcement");
    }

    [Test]
    [Category(Awaits028)]
    public async Task Assignment_Should_RecordAnOccurrenceNamingTheTeam_When_ATeamIsAsked()
    {
        var review = await Banking.OpenPlanReviewAsync(lead);

        await Api.Reviews(lead).AssignAsync(acmeBanking, review, new ReviewAssignmentInput(acmeQaTeam, null), HttpStatusCode.Created, Cancellation);

        var occurrences = await ReviewRows.OccurrenceCountAsync(acme, review, "review.requested", Cancellation);
        var payload = await ReviewRows.OccurrencePayloadAsync(acme, review, "review.requested", Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(occurrences, Is.EqualTo(1));
            Assert.That(payload, Does.Contain($"\"assigneeTeamId\": \"{acmeQaTeam:D}\""), "the payload's two assignee arms are exactly one id");
            Assert.That(payload, Does.Contain("\"assigneeUserId\": null"));
        });
    }

    [Test]
    [Category(Awaits028)]
    public async Task Assignment_Should_RefuseUserIdAndWriteNothing_When_NeitherIsNamed()
    {
        var review = await Banking.OpenPlanReviewAsync(lead);

        var response = await Api.Reviews(lead).AssignRawAsync(acmeBanking, review, new ReviewAssignmentInput(null, null), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        var stored = await ReviewRows.AssignmentCountAsync(acme, review, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.ErrorFields(response), Does.Contain("userId"));
            Assert.That(stored, Is.Zero);
        });
    }

    [Test]
    [Category(Awaits028)]
    public async Task Assignment_Should_RefuseUserIdAndWriteNeitherHalf_When_BothAreNamed()
    {
        var review = await Banking.OpenPlanReviewAsync(lead);

        var response = await Api.Reviews(lead).AssignRawAsync(acmeBanking, review, new ReviewAssignmentInput(acmeQaTeam, engineerId), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), $"the rule is exactly one: {response.Content}");
        var stored = await ReviewRows.AssignmentCountAsync(acme, review, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.ErrorFields(response), Does.Contain("userId"));
            Assert.That(stored, Is.Zero);
        });
    }

    [Test]
    [Category(Awaits028)]
    public async Task Assignment_Should_RefuseUserId_When_TheColleagueCannotSeeTheProject()
    {
        var review = await Banking.OpenPlanReviewAsync(lead);

        var response = await Api.Reviews(lead).AssignRawAsync(acmeBanking, review, new ReviewAssignmentInput(null, noGrantId), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), $"company membership is the wrong bar: {response.Content}");
        var stored = await ReviewRows.AssignmentCountAsync(acme, review, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.ErrorFields(response), Does.Contain("userId"));
            Assert.That(stored, Is.Zero);
        });
    }

    [Test]
    [Category(Awaits028)]
    public async Task Assignment_Should_RefuseWithTheNoGrantSentence_When_TheAccountIsASiblingCompanys()
    {
        var review = await Banking.OpenPlanReviewAsync(lead);
        var noGrantRefusal = await Api.Reviews(lead).AssignRawAsync(acmeBanking, review, new ReviewAssignmentInput(null, noGrantId), Cancellation);

        var response = await Api.Reviews(lead).AssignRawAsync(acmeBanking, review, new ReviewAssignmentInput(null, outsiderId), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), $"the id satisfies the FK, the company and RLS: {response.Content}");
        var stored = await ReviewRows.AssignmentCountAsync(acme, review, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(
                ApiClient.FieldErrors(response, "userId"),
                Is.EqualTo(ApiClient.FieldErrors(noGrantRefusal, "userId")).And.Not.Empty,
                "the same sentence, or the endpoint is an oracle for which accounts exist (§6t)");
            Assert.That(stored, Is.Zero);
        });
    }

    [Test]
    [Category(Awaits028)]
    public async Task Assignment_Should_RefuseUserId_When_TheSubmitterIsAsked()
    {
        var review = await Banking.OpenPlanReviewAsync(lead);

        var response = await Api.Reviews(lead).AssignRawAsync(acmeBanking, review, new ReviewAssignmentInput(null, leadId), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), $"their own review would never count: {response.Content}");
        var stored = await ReviewRows.AssignmentCountAsync(acme, review, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.ErrorFields(response), Does.Contain("userId"));
            Assert.That(stored, Is.Zero);
        });
    }

    [Test]
    [Category(Awaits028)]
    public async Task Assignment_Should_RefuseTeamId_When_TheTeamIsASiblingCompanys()
    {
        var review = await Banking.OpenPlanReviewAsync(lead);

        var response = await Api.Reviews(lead).AssignRawAsync(acmeBanking, review, new ReviewAssignmentInput(umbraTeam, null), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        var stored = await ReviewRows.AssignmentCountAsync(acme, review, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.ErrorFields(response), Does.Contain("teamId"));
            Assert.That(stored, Is.Zero, "an unchecked team_id is a stored reference nothing validated");
        });
    }

    [Test]
    [Category(Awaits028)]
    public async Task Assignment_Should_Refuse409_When_TheReviewHasClosed()
    {
        var plan = await Banking.PlanAsync(lead, "Release 6.1");
        await Banking.MovePlanAsync(lead, plan, PlanStatusInputStatus.IN_REVIEW);
        var review = (await Banking.OnlyReviewAsync(lead, ReviewSubjectType.PLAN, plan)).Id;
        await Banking.MovePlanAsync(lead, plan, PlanStatusInputStatus.APPROVED);

        var response = await Api.Reviews(lead).AssignRawAsync(acmeBanking, review, new ReviewAssignmentInput(null, engineerId), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
        Assert.That(await ReviewRows.AssignmentCountAsync(acme, review, Cancellation), Is.Zero);
    }

    [Test]
    [Category(Awaits028)]
    public async Task Assignment_Should_DeleteTheRowAndAnswerTheReview_When_TheRequestIsWithdrawn()
    {
        var review = await Banking.OpenPlanReviewAsync(lead);
        var assignment = ReviewFlow.NewestAssignmentId(await Api.Reviews(lead).AssignAsync(
            acmeBanking, review, new ReviewAssignmentInput(null, engineerId), HttpStatusCode.Created, Cancellation));

        var after = await Api.Reviews(lead).UnassignAsync(acmeBanking, review, assignment, HttpStatusCode.OK, Cancellation);

        var stored = await ReviewRows.AssignmentCountAsync(acme, review, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(after.Assignees, Is.Empty, "200 with the whole review, not 204");
            Assert.That(stored, Is.Zero, "a worklist entry leaves no tombstone");
        });
    }

    [Test]
    [Category(Awaits028)]
    public async Task Assignment_Should_Answer404AndDeleteNothing_When_TheAssignmentIsAnotherReviews()
    {
        var mine = await Banking.OpenPlanReviewAsync(lead);
        var other = await Banking.OpenPlanReviewAsync(lead);
        var assignment = ReviewFlow.NewestAssignmentId(await Api.Reviews(lead).AssignAsync(
            acmeBanking, other, new ReviewAssignmentInput(null, engineerId), HttpStatusCode.Created, Cancellation));

        var response = await Api.Reviews(lead).UnassignRawAsync(acmeBanking, mine, assignment, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "found in the review, never by id alone");
        Assert.That(await ReviewRows.AssignmentCountAsync(acme, other, Cancellation), Is.EqualTo(1));
    }

    [Test]
    [Category(Awaits028)]
    public async Task Assignment_Should_AnswerABodiless404_When_TheAssignmentIdNamesNothing()
    {
        var review = await Banking.OpenPlanReviewAsync(lead);

        var response = await Api.Reviews(lead).UnassignRawAsync(acmeBanking, review, Ids.NewId(), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That(response.Content, Is.Empty, "identical to the review's own 404, so the pair probes nothing (§6t)");
    }

    [Test]
    [Category(Awaits028)]
    public async Task Assignment_Should_Refuse409AndKeepTheRow_When_AWithdrawalComesAfterTheReviewClosed()
    {
        var plan = await Banking.PlanAsync(lead, "Release 6.2");
        await Banking.MovePlanAsync(lead, plan, PlanStatusInputStatus.IN_REVIEW);
        var review = (await Banking.OnlyReviewAsync(lead, ReviewSubjectType.PLAN, plan)).Id;
        var assignment = ReviewFlow.NewestAssignmentId(await Api.Reviews(lead).AssignAsync(
            acmeBanking, review, new ReviewAssignmentInput(null, engineerId), HttpStatusCode.Created, Cancellation));
        await Banking.MovePlanAsync(lead, plan, PlanStatusInputStatus.APPROVED);

        var response = await Api.Reviews(lead).UnassignRawAsync(acmeBanking, review, assignment, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
        Assert.That(await ReviewRows.AssignmentCountAsync(acme, review, Cancellation), Is.EqualTo(1));
    }

    [Test]
    [Category(Awaits028)]
    public async Task Assignment_Should_TakeOnlyTheTeamsRequest_When_TheTeamIsDeleted()
    {
        var plan = await Banking.PlanAsync(lead, "Release 6.3");
        await Banking.MovePlanAsync(lead, plan, PlanStatusInputStatus.IN_REVIEW);
        var review = (await Banking.OnlyReviewAsync(lead, ReviewSubjectType.PLAN, plan)).Id;
        await Api.Reviews(lead).AssignAsync(acmeBanking, review, new ReviewAssignmentInput(acmeQaTeam, null), HttpStatusCode.Created, Cancellation);
        await Api.Reviews(lead).AssignAsync(acmeBanking, review, new ReviewAssignmentInput(null, engineerId), HttpStatusCode.Created, Cancellation);

        await Seed.DeleteTeamRowAsync(acme, acmeQaTeam, Cancellation);

        var stored = await ReviewRows.AssignmentCountAsync(acme, review, Cancellation);
        var served = await Banking.OnlyReviewAsync(lead, ReviewSubjectType.PLAN, plan);
        Assert.Multiple(() =>
        {
            Assert.That(stored, Is.EqualTo(1), "a request is lost, not authority; the person asked individually is untouched");
            Assert.That(served.Assignees.Select(asked => asked.User?.Id), Is.EqualTo(new Guid?[] { engineerId }));
        });
    }

    [Test]
    [Category(Awaits028)]
    public async Task Assignment_Should_ServeAskedAndSpokeAsTwoLists_When_TheAskedReviewerSpeaks()
    {
        var review = await Banking.OpenPlanReviewAsync(lead);
        await Api.Reviews(lead).AssignAsync(acmeBanking, review, new ReviewAssignmentInput(null, engineerId), HttpStatusCode.Created, Cancellation);

        var trail = await Api.Reviews(engineer).ParticipateAsync(
            acmeBanking, review, new ReviewVerdictDto { Verdict = "LGTM", Comment = "Looks right" }, HttpStatusCode.Created, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(trail.Assignees.Select(asked => asked.User?.Id), Is.EqualTo(new Guid?[] { engineerId }));
            Assert.That(trail.Participations.Select(spoke => spoke.User?.Id), Is.EqualTo(new Guid?[] { engineerId }), "the same person in both lists");
        });
    }
}

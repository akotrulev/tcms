using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Project;

/// <summary>Comments — the tier below review, and a thread one level deep; resolving one is the reviewing tier's act.</summary>
public sealed partial class ReviewEndpointTests
{
    [Test]
    public async Task Comments_Should_LetAMemberComment_When_TheReviewIsOfAPlan()
    {
        var review = await Banking.OpenPlanReviewAsync(lead);

        var thread = await Api.Reviews(colleague).CommentAsync(
            acmeBanking, review, new ReviewCommentInput("Is the migration suite in scope?", null), HttpStatusCode.Created, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(thread.Comments[0].Body, Is.EqualTo("Is the migration suite in scope?"), "project:contribute, whatever the subject — the one-key decision");
            Assert.That(thread.Comments[0].Author?.Id, Is.EqualTo(colleagueId));
            Assert.That(thread.Comments[0].ResolvedAt, Is.Null);
            Assert.That(thread.Comments[0].Replies, Is.Empty);
        });
    }

    [Test]
    public async Task Comments_Should_HangTheReplyUnderItsRoot_When_ARootIsAnswered()
    {
        var review = await Banking.OpenPlanReviewAsync(lead);
        var root = ReviewFlow.NewestCommentId(await Api.Reviews(colleague).CommentAsync(
            acmeBanking, review, new ReviewCommentInput("Is the migration suite in scope?", null), HttpStatusCode.Created, Cancellation));

        var thread = await Api.Reviews(engineer).CommentAsync(
            acmeBanking, review, new ReviewCommentInput("It is — added last week.", root), HttpStatusCode.Created, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(thread.Comments, Has.Count.EqualTo(1), "one thread, not two entries");
            Assert.That(thread.Comments[0].Replies.Select(reply => reply.Body), Is.EqualTo(new[] { "It is — added last week." }));
            Assert.That(thread.Comments[0].Replies[0].Replies, Is.Empty, "exactly one level");
        });
    }

    [Test]
    public async Task Comments_Should_RefuseTheParentAndWriteNothing_When_ItIsAReply()
    {
        var review = await Banking.OpenPlanReviewAsync(lead);
        var root = ReviewFlow.NewestCommentId(await Api.Reviews(colleague).CommentAsync(
            acmeBanking, review, new ReviewCommentInput("Root", null), HttpStatusCode.Created, Cancellation));
        var reply = ReviewFlow.NewestCommentId(await Api.Reviews(engineer).CommentAsync(
            acmeBanking, review, new ReviewCommentInput("Reply", root), HttpStatusCode.Created, Cancellation));

        var response = await Api.Reviews(colleague).CommentRawAsync(acmeBanking, review, new ReviewCommentInput("Reply to the reply", reply), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        var stored = await ReviewRows.CommentCountAsync(acme, review, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.ErrorFields(response), Does.Contain("parentId"), "a thread has a bottom");
            Assert.That(stored, Is.EqualTo(2), "a refused reply must write nothing");
        });
    }

    [Test]
    public async Task Comments_Should_RefuseTheParentAndStoreNothing_When_ItBelongsToAnotherReview()
    {
        var mine = await Banking.OpenPlanReviewAsync(lead);
        var theirs = await Banking.OpenPlanReviewAsync(lead);
        var foreign = ReviewFlow.NewestCommentId(await Api.Reviews(colleague).CommentAsync(
            acmeBanking, theirs, new ReviewCommentInput("Somewhere else", null), HttpStatusCode.Created, Cancellation));

        var response = await Api.Reviews(colleague).CommentRawAsync(
            acmeBanking, mine, new ReviewCommentInput("Threaded onto the wrong conversation", foreign), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), $"the id satisfies the FK, the company and RLS: {response.Content}");
        var onMine = await ReviewRows.CommentCountAsync(acme, mine, Cancellation);
        var onTheirs = await ReviewRows.CommentCountAsync(acme, theirs, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.ErrorFields(response), Does.Contain("parentId"));
            Assert.That(onMine, Is.Zero);
            Assert.That(onTheirs, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task Comments_Should_RefuseTheBodyAndWriteNothing_When_ItIsBlank()
    {
        var review = await Banking.OpenPlanReviewAsync(lead);

        var response = await Api.Reviews(colleague).CommentRawAsync(acmeBanking, review, new ReviewCommentInput("   ", null), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        var stored = await ReviewRows.CommentCountAsync(acme, review, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.ErrorFields(response), Does.Contain("body"));
            Assert.That(stored, Is.Zero);
        });
    }

    [Test]
    public async Task Comments_Should_RefuseTheBody_When_ItIsPastTheLengthBound()
    {
        var review = await Banking.OpenPlanReviewAsync(lead);

        var response = await Api.Reviews(colleague).CommentRawAsync(acmeBanking, review, new ReviewCommentInput(new string('x', 5_001), null), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.ErrorFields(response), Does.Contain("body"));
    }

    [Test]
    public async Task Comments_Should_Refuse409WithTheVerdictsSentence_When_TheReviewHasClosed()
    {
        var plan = await Banking.PlanAsync(lead, "Release 6.1");
        await Banking.MovePlanAsync(lead, plan, PlanStatusInputStatus.IN_REVIEW);
        var review = (await Banking.OnlyReviewAsync(lead, ReviewSubjectType.PLAN, plan)).Id;
        await Banking.MovePlanAsync(lead, plan, PlanStatusInputStatus.APPROVED);

        var response = await Api.Reviews(colleague).CommentRawAsync(acmeBanking, review, new ReviewCommentInput("One more thought", null), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
        var stored = await ReviewRows.CommentCountAsync(acme, review, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.Deserialize<Problem>(response).Detail, Does.Contain("Submit the plan for review again"), "one spelling, one way out");
            Assert.That(stored, Is.Zero);
        });
    }

    [Test]
    public async Task Comments_Should_NameWhoResolvedIt_When_AnEngineerResolvesAThread()
    {
        var review = await Banking.OpenPlanReviewAsync(lead);
        var root = ReviewFlow.NewestCommentId(await Api.Reviews(colleague).CommentAsync(
            acmeBanking, review, new ReviewCommentInput("Is the migration suite in scope?", null), HttpStatusCode.Created, Cancellation));

        var thread = await Api.Reviews(engineer).ResolveAsync(
            acmeBanking, review, root, new ReviewCommentResolutionInput(true), HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(thread.Comments[0].ResolvedAt, Is.Not.Null);
            Assert.That(thread.Comments[0].ResolvedBy?.Id, Is.EqualTo(engineerId), "a resolution without its actor is not a record");
        });
    }

    [Test]
    public async Task Comments_Should_Refuse403_When_AReaderResolvesARemark()
    {
        var review = await Banking.OpenPlanReviewAsync(lead);
        var root = ReviewFlow.NewestCommentId(await Api.Reviews(colleague).CommentAsync(
            acmeBanking, review, new ReviewCommentInput("Open", null), HttpStatusCode.Created, Cancellation));

        var response = await Api.Reviews(reader).ResolveRawAsync(acmeBanking, review, root, new ReviewCommentResolutionInput(true), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), $"closing a remark is a write, and a reader writes none: {response.Content}");
        Assert.That(await ReviewRows.ResolvedCountAsync(acme, review, Cancellation), Is.Zero);
    }

    [Test]
    public async Task Comments_Should_RefuseTheResolution_When_TheCommentIsAReply()
    {
        var review = await Banking.OpenPlanReviewAsync(lead);
        var root = ReviewFlow.NewestCommentId(await Api.Reviews(colleague).CommentAsync(
            acmeBanking, review, new ReviewCommentInput("Root", null), HttpStatusCode.Created, Cancellation));
        var reply = ReviewFlow.NewestCommentId(await Api.Reviews(engineer).CommentAsync(
            acmeBanking, review, new ReviewCommentInput("Reply", root), HttpStatusCode.Created, Cancellation));

        var response = await Api.Reviews(engineer).ResolveRawAsync(acmeBanking, review, reply, new ReviewCommentResolutionInput(true), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        var resolved = await ReviewRows.ResolvedCountAsync(acme, review, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.ErrorFields(response), Does.Contain("resolved"), "half a conversation is not dealt with");
            Assert.That(resolved, Is.Zero);
        });
    }

    [Test]
    public async Task Comments_Should_ClearBothColumns_When_AThreadIsReopened()
    {
        var review = await Banking.OpenPlanReviewAsync(lead);
        var root = ReviewFlow.NewestCommentId(await Api.Reviews(colleague).CommentAsync(
            acmeBanking, review, new ReviewCommentInput("Root", null), HttpStatusCode.Created, Cancellation));
        await Api.Reviews(engineer).ResolveAsync(acmeBanking, review, root, new ReviewCommentResolutionInput(true), HttpStatusCode.OK, Cancellation);

        var thread = await Api.Reviews(engineer).ResolveAsync(
            acmeBanking, review, root, new ReviewCommentResolutionInput(false), HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(thread.Comments[0].ResolvedAt, Is.Null);
            Assert.That(thread.Comments[0].ResolvedBy, Is.Null, "a resolver left on a re-opened thread reads as an unexplained undo");
        });
    }

    [Test]
    public async Task Comments_Should_RestampNothing_When_AResolvedThreadIsResolvedAgain()
    {
        var review = await Banking.OpenPlanReviewAsync(lead);
        var root = ReviewFlow.NewestCommentId(await Api.Reviews(colleague).CommentAsync(
            acmeBanking, review, new ReviewCommentInput("Root", null), HttpStatusCode.Created, Cancellation));
        var first = await Api.Reviews(engineer).ResolveAsync(
            acmeBanking, review, root, new ReviewCommentResolutionInput(true), HttpStatusCode.OK, Cancellation);

        var again = await Api.Reviews(engineer).ResolveAsync(
            acmeBanking, review, root, new ReviewCommentResolutionInput(true), HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(again.Comments[0].ResolvedAt, Is.EqualTo(first.Comments[0].ResolvedAt), "a 200 that changes nothing");
            Assert.That(again.Comments[0].ResolvedBy?.Id, Is.EqualTo(engineerId));
        });
    }

    [Test]
    public async Task Comments_Should_RefuseTheResolution_When_ResolvedIsAbsent()
    {
        var review = await Banking.OpenPlanReviewAsync(lead);
        var root = ReviewFlow.NewestCommentId(await Api.Reviews(colleague).CommentAsync(
            acmeBanking, review, new ReviewCommentInput("Root", null), HttpStatusCode.Created, Cancellation));

        var response = await Api.Reviews(engineer).ResolveRawAsync(acmeBanking, review, root, "{}", Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), $"not a silent no-op: {response.Content}");
        Assert.That(ApiClient.ErrorFields(response), Does.Contain("resolved"));
    }

    [Test]
    public async Task Comments_Should_Answer404AndResolveNothing_When_TheCommentBelongsToAnotherReview()
    {
        var mine = await Banking.OpenPlanReviewAsync(lead);
        var theirs = await Banking.OpenPlanReviewAsync(lead);
        var foreign = ReviewFlow.NewestCommentId(await Api.Reviews(colleague).CommentAsync(
            acmeBanking, theirs, new ReviewCommentInput("Somewhere else", null), HttpStatusCode.Created, Cancellation));

        var response = await Api.Reviews(engineer).ResolveRawAsync(acmeBanking, mine, foreign, new ReviewCommentResolutionInput(true), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "resolved through the review, never by id alone");
        Assert.That(await ReviewRows.ResolvedCountAsync(acme, theirs, Cancellation), Is.Zero, "the row it named is untouched");
    }

    [Test]
    public async Task Comments_Should_Answer404_When_TheCommentIdNamesNothing()
    {
        var review = await Banking.OpenPlanReviewAsync(lead);

        var response = await Api.Reviews(engineer).ResolveRawAsync(acmeBanking, review, Ids.NewId(), new ReviewCommentResolutionInput(true), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task Comments_Should_Answer404AndWriteNothing_When_TheMemberHoldsNoGrant()
    {
        var review = await Banking.OpenPlanReviewAsync(lead);

        var response = await Api.Reviews(noGrant).CommentRawAsync(acmeBanking, review, new ReviewCommentInput("Can I see this?", null), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "only the project grant separates them — 404, never 403 (§6t)");
        Assert.That(await ReviewRows.CommentCountAsync(acme, review, Cancellation), Is.Zero);
    }
}

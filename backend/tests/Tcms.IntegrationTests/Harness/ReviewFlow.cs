using System.Net;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness.Dtos;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Drives the artifacts whose ladders write the review record (plan 026 Q6), through the real endpoints, in one
/// project: a plan created and moved, a suite moved, cases moved in bulk — and reads the subject's reviews back. Every
/// step asserts the answer the test depends on, so a fixture that did not happen fails as itself.
/// </summary>
public sealed class ReviewFlow(ApiClient api, Guid projectId, IIdGenerator ids, CancellationToken cancellationToken)
{
    /// <summary>A plan called <paramref name="name"/> with an empty scope, created by the bearer of <paramref name="token"/>.</summary>
    public async Task<Guid> PlanAsync(string token, string name)
    {
        var plan = await api.Plans(token).CreateAsync(projectId, new PlanDraftDto { Name = name }, HttpStatusCode.Created, cancellationToken);
        return plan.Id;
    }

    /// <summary>Moves the plan to <paramref name="status"/>, which must answer 200.</summary>
    public Task<TestPlan> MovePlanAsync(string token, Guid planId, PlanStatusInputStatus status) =>
        api.Plans(token).SetStatusAsync(projectId, planId, new PlanStatusInput(status), HttpStatusCode.OK, cancellationToken);

    /// <summary>The move without its answer asserted — for the tests whose subject is the refusal.</summary>
    public Task<RestSharp.RestResponse> AttemptPlanMoveAsync(string token, Guid planId, PlanStatusInputStatus status) =>
        api.Plans(token).SetStatusRawAsync(projectId, planId, new PlanStatusInput(status), cancellationToken);

    /// <summary>A plan the bearer of <paramref name="token"/> created and submitted, and the id of the review that opened.</summary>
    public async Task<Guid> OpenPlanReviewAsync(string token)
    {
        var plan = await PlanAsync(token, $"Release {ids.NewId():N}");
        await MovePlanAsync(token, plan, PlanStatusInputStatus.IN_REVIEW);
        return (await OnlyReviewAsync(token, ReviewSubjectType.PLAN, plan)).Id;
    }

    /// <summary>A plan taken all the way to APPROVED by the bearer of <paramref name="token"/>.</summary>
    public async Task<Guid> ApprovedPlanAsync(string token, string name)
    {
        var plan = await PlanAsync(token, name);
        await MovePlanAsync(token, plan, PlanStatusInputStatus.IN_REVIEW);
        await MovePlanAsync(token, plan, PlanStatusInputStatus.APPROVED);
        return plan;
    }

    /// <summary>Renames the plan, which must answer 200 — an edit, the trigger of the edit-after-approval rule.</summary>
    public Task<TestPlan> RenamePlanAsync(string token, Guid planId, string name) =>
        api.Plans(token).RenameAsync(projectId, planId, new PlanRenameDto { Name = name }, HttpStatusCode.OK, cancellationToken);

    /// <summary>Puts <paramref name="suiteId"/> in the plan's scope at its current lock version: a scope change writes a plan version.</summary>
    public async Task<TestPlan> AddSuiteToPlanAsync(string token, Guid planId, Guid suiteId)
    {
        var plan = await api.Plans(token).GetAsync(projectId, planId, cancellationToken);
        return await api.Plans(token).RescopeAsync(
            projectId, planId, new PlanScopeDto { Name = plan.Name, SuiteIds = [suiteId] }, plan.LockVersion, HttpStatusCode.OK, cancellationToken);
    }

    /// <summary>Moves the suite to <paramref name="status"/> on its own ladder, which must answer 200.</summary>
    public Task<Suite> MoveSuiteAsync(string token, Guid suiteId, LifecycleStatus status) =>
        api.Suites(token).SetStatusAsync(projectId, suiteId, new SuiteStatusInput(status), HttpStatusCode.OK, cancellationToken);

    /// <summary>Sets the cases' lifecycle status in one bulk operation, which must change every one of them.</summary>
    public async Task<BulkResult> MoveCasesAsync(string token, LifecycleStatus status, params Guid[] caseIds)
    {
        var result = await api.Cases(token).BulkAsync(
            projectId,
            new BulkOperation(BulkOperationAction.SET_STATUS, caseIds, false, new BulkPayload(null, null, null, status, null, null, null, null)),
            HttpStatusCode.OK,
            cancellationToken);
        Assert.That(result.Changed, Has.Count.EqualTo(caseIds.Length), "the fixture depends on the bulk operation changing every case");
        return result;
    }

    /// <summary>The subject's reviews, newest first.</summary>
    public Task<IReadOnlyList<Review>> ReviewsOfAsync(string token, ReviewSubjectType subjectType, Guid subjectId) =>
        api.Reviews(token).ListAsync(projectId, subjectType, subjectId, cancellationToken);

    /// <summary>The subject's one review; fails the test when it has none or several.</summary>
    public async Task<Review> OnlyReviewAsync(string token, ReviewSubjectType subjectType, Guid subjectId)
    {
        var reviews = await ReviewsOfAsync(token, subjectType, subjectId);
        Assert.That(reviews, Has.Count.EqualTo(1), $"expected exactly one review of {subjectType} {subjectId}");
        return reviews[0];
    }

    /// <summary>
    /// The newest comment of a re-rendered review: the last root, or the last reply under it when it has one — the render
    /// is oldest first at both levels.
    /// </summary>
    public static Guid NewestCommentId(Review review)
    {
        ArgumentNullException.ThrowIfNull(review);
        var root = review.Comments[^1];
        return root.Replies.Count == 0 ? root.Id : root.Replies[^1].Id;
    }

    /// <summary>The newest request to review, the render being oldest first.</summary>
    public static Guid NewestAssignmentId(Review review)
    {
        ArgumentNullException.ThrowIfNull(review);
        return review.Assignees[^1].Id;
    }
}

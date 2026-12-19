using System.Text.Json.Nodes;
using Tcms.Http;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using AuditEventEntity = Tcms.Tenancy.Persistence.AuditEvent;
using ReviewSubjectType = Tcms.Project.ReviewSubjectType;
using TestPlanRow = Tcms.Execution.Persistence.TestPlan;

namespace Tcms.Execution.Plans;

/// <summary>
/// Moving a plan along its ladder — the Java <c>PlanStatusService</c>. The key is read from the row
/// (<see cref="PlanLifecycle.PermissionFor"/> needs both ends), and an unreadable status asks the lower one, so a caller who
/// may not touch plans is refused before learning the vocabulary. No <c>If-Match</c>: the request names an absolute target.
/// </summary>
internal sealed class PlanStatusService(
    TcmsDbContext db,
    ProjectScope scope,
    PlanService views,
    IReviewLadder reviews,
    ITokenContext token,
    TimeProvider time,
    IIdGenerator ids) : IPlanStatusService
{
    public Task<PlanWrite> SetStatusAsync(
        Guid userId, Guid projectId, Guid planId, PlanStatusBody request, CancellationToken cancellationToken) =>
        PlanWrite.OrStaleAsync(() => GatedAsync(userId, projectId, planId, PlanLifecycle.Parse(request.Status), cancellationToken));

    private async Task<PlanWrite> GatedAsync(
        Guid userId, Guid projectId, Guid planId, string? requested, CancellationToken cancellationToken)
    {
        if (!await scope.IsVisibleAsync(userId, projectId, cancellationToken)
            || await db.LivePlanAsync(projectId, planId, cancellationToken) is not { } plan)
        {
            return new PlanWrite.NotFound();
        }

        var permission = requested is null ? PlanLifecycle.EditPlan : PlanLifecycle.PermissionFor(plan.Status, requested);
        if (!await scope.HoldsAsync(userId, projectId, permission, cancellationToken))
        {
            return new PlanWrite.Forbidden();
        }

        if (requested is null)
        {
            return new PlanWrite.Invalid(new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
            {
                ["status"] = ["Choose a status: DRAFT, IN_REVIEW or APPROVED."],
            });
        }

        return PlanLifecycle.Decide(plan.Status, requested) switch
        {
            PlanLifecycle.Decision.Refused refused => new PlanWrite.Refused(refused.Message),
            PlanLifecycle.Decision.Unchanged => new PlanWrite.Updated(await views.ViewOfAsync(plan, cancellationToken)),
            PlanLifecycle.Decision.Move move => await MoveAsync(userId, plan, move.Target, cancellationToken),
            _ => throw new InvalidOperationException("Unmapped ladder decision."),
        };
    }

    /// <summary>
    /// The review policy is asked after the ladder agrees the move exists and before anything is written; only an approval can
    /// be refused. The status, the review record and the audit row commit together, and the version the review pins is the
    /// plan's current one, since a status mints none.
    /// </summary>
    private async Task<PlanWrite> MoveAsync(Guid userId, TestPlanRow plan, string target, CancellationToken cancellationToken)
    {
        var standing = PlanLifecycle.StandingOf(target);
        if (await reviews.RefusesAsync(plan.ProjectId, ReviewSubjectType.Plan, plan.Id, standing, userId, cancellationToken)
            is { } policy)
        {
            return new PlanWrite.Refused(policy);
        }

        var now = time.GetUtcNow();
        var previous = plan.Status;
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        plan.ApplyStatus(target, userId, now);
        await db.SaveChangesAsync(cancellationToken);
        await reviews.MovedAsync(
            plan.ProjectId, ReviewSubjectType.Plan, plan.Id, plan.CurrentVersionNo, standing, userId, now, cancellationToken);
        db.Add(AuditEventEntity.Record(
            ids.NewId(), plan.CompanyId, plan.ProjectId, userId, token.Token?.TokenId, PlanLifecycle.ActionFor(target), "test_plan",
            [plan.Id], new JsonObject { ["key"] = plan.Key, ["from"] = previous, ["to"] = target }.ToJsonString(), now));
        await db.SaveChangesAsync(cancellationToken);
        var view = await views.ViewOfAsync(plan, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new PlanWrite.Updated(view);
    }
}

using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Tcms.Execution.Persistence;
using Tcms.Http;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using AuditEventEntity = Tcms.Tenancy.Persistence.AuditEvent;

namespace Tcms.Execution.Plans;

/// <summary>
/// Removing a plan — the Java <c>PlanDeleteService</c>, gate <c>project:contribute</c>. Refused while a live run names it, with the
/// count, because those runs would point at a plan nobody can open. The delete is soft and nothing cascades.
/// </summary>
internal sealed class PlanDeleteService(TcmsDbContext db, ProjectScope scope, ITokenContext token, TimeProvider time, IIdGenerator ids)
{
    private const string Contribute = "project:contribute";

    public Task<PlanWrite> DeleteAsync(Guid userId, Guid projectId, Guid planId, CancellationToken cancellationToken) =>
        PlanWrite.OrStaleAsync(async () =>
            PlanWrite.RefusedBy(await scope.WriteGateAsync(userId, projectId, Contribute, cancellationToken))
            ?? await ApplyAsync(userId, projectId, planId, cancellationToken));

    /// <summary>The sentence naming what stands in the way of the delete.</summary>
    internal static string RunsInTheWay(int liveRuns)
    {
        var (have, those) = liveRuns == 1 ? ("test run has", "that run") : ("test runs have", "those runs");
        return $"{liveRuns} {have} been executed against this plan, so deleting it would leave {those} pointing at a plan "
            + $"nobody can open. Delete {those} first if this plan really was never used.";
    }

    private async Task<PlanWrite> ApplyAsync(Guid userId, Guid projectId, Guid planId, CancellationToken cancellationToken)
    {
        if (await db.LivePlanAsync(projectId, planId, cancellationToken) is not { } plan)
        {
            return new PlanWrite.NotFound();
        }

        var liveRuns = await db.Set<TestRun>()
            .CountAsync(run => run.ProjectId == projectId && run.PlanId == planId && run.DeletedAt == null, cancellationToken);
        if (liveRuns > 0)
        {
            return new PlanWrite.Refused(RunsInTheWay(liveRuns));
        }

        var now = time.GetUtcNow();
        plan.SoftDelete(userId, now);
        db.Add(AuditEventEntity.Record(
            ids.NewId(), plan.CompanyId, projectId, userId, token.Token?.TokenId, "plan.deleted", "test_plan", [plan.Id],
            new JsonObject { ["key"] = plan.Key, ["name"] = plan.Name }.ToJsonString(), now));
        await db.SaveChangesAsync(cancellationToken);
        return new PlanWrite.Deleted();
    }
}

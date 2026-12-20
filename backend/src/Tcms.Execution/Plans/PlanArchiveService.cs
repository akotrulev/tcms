using System.Text.Json.Nodes;
using Tcms.Http;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using AuditEventEntity = Tcms.Tenancy.Persistence.AuditEvent;

namespace Tcms.Execution.Plans;

/// <summary>
/// Putting a plan away, or bringing it back — the Java <c>PlanArchiveService</c>, gate <c>project:contribute</c>. It changes what the
/// list shows and nothing else: the status, the scope and every gate stay. Asking for the state the plan is in writes nothing.
/// </summary>
internal sealed class PlanArchiveService(
    TcmsDbContext db, ProjectScope scope, PlanService views, ITokenContext token, TimeProvider time, IIdGenerator ids)
{
    private const string Contribute = "project:contribute";

    public Task<PlanWrite> SetArchivedAsync(
        Guid userId, Guid projectId, Guid planId, PlanArchiveBody request, CancellationToken cancellationToken) =>
        PlanWrite.OrStaleAsync(async () =>
            PlanWrite.RefusedBy(await scope.WriteGateAsync(userId, projectId, Contribute, cancellationToken))
            ?? await ApplyAsync(userId, projectId, planId, request.Archived, cancellationToken));

    /// <summary>A body with no flag is refused before the plan is looked up: it is malformed whichever plan it names.</summary>
    private async Task<PlanWrite> ApplyAsync(
        Guid userId, Guid projectId, Guid planId, bool? requested, CancellationToken cancellationToken)
    {
        if (requested is not { } archived)
        {
            return new PlanWrite.Invalid(new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
            {
                ["archived"] =
                [
                    "Say whether this plan should be archived: true to take it out of the plan list, false to put it back.",
                ],
            });
        }

        if (await db.LivePlanAsync(projectId, planId, cancellationToken) is not { } plan)
        {
            return new PlanWrite.NotFound();
        }

        if (archived != (plan.ArchivedAt is not null))
        {
            var now = time.GetUtcNow();
            plan.ApplyArchived(archived, userId, now);
            db.Add(AuditEventEntity.Record(
                ids.NewId(), plan.CompanyId, projectId, userId, token.Token?.TokenId, archived ? "plan.archived" : "plan.unarchived",
                "test_plan", [plan.Id], new JsonObject { ["key"] = plan.Key, ["name"] = plan.Name }.ToJsonString(), now));
            await db.SaveChangesAsync(cancellationToken);
        }

        return new PlanWrite.Updated(await views.ViewOfAsync(plan, cancellationToken));
    }
}

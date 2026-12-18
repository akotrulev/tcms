using Microsoft.EntityFrameworkCore;
using Tcms.Execution.Persistence;
using Tcms.Tenancy.Persistence;
using TestPlanRow = Tcms.Execution.Persistence.TestPlan;

namespace Tcms.Execution.Plans;

/// <summary>
/// Cloning one plan — the Java <c>PlanCloneService</c>, gate <c>plan:create</c> alone (every role holding it also holds
/// <c>plan:edit</c>). A clone carries everything a plan's detail holds, so it is validated as an edit and written by the
/// create: one key allocator, a version 1 of its own, a DRAFT. The criteria are copied as stored and not re-validated, so a
/// retired metric does not make a plan uncloneable.
/// </summary>
internal sealed class PlanCloneService(TcmsDbContext db, ProjectScope scope, PlanCreateService creates, ICaseFacts cases)
{
    private const string CreatePlan = "plan:create";

    public async Task<PlanWrite> CloneAsync(
        Guid userId,
        Guid projectId,
        Guid planId,
        PlanCloneBody request,
        string? idempotencyKey,
        CancellationToken cancellationToken) =>
        PlanWrite.RefusedBy(await scope.WriteGateAsync(userId, projectId, CreatePlan, cancellationToken))
        ?? await creates.ReplayOfAsync(projectId, idempotencyKey, cancellationToken)
        ?? await CopyAsync(userId, projectId, planId, request, idempotencyKey, cancellationToken);

    /// <summary>A replayed key is answered before this, so a retry gets the plan it made even if the source has since changed.</summary>
    private async Task<PlanWrite> CopyAsync(
        Guid userId,
        Guid projectId,
        Guid planId,
        PlanCloneBody request,
        string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        if (await db.LivePlanAsync(projectId, planId, cancellationToken) is not { } source)
        {
            return new PlanWrite.NotFound();
        }

        var stored = PlanScope.OfItems(await db.Set<PlanScopeItem>().AsNoTracking()
            .Where(item => item.PlanId == source.Id)
            .ToListAsync(cancellationToken));
        var validated = PlanEdit.ValidateCreate(
            Derive(source, stored, request.Name),
            await cases.LiveSuiteIdsAsync(projectId, stored.AllSuiteIds(), cancellationToken),
            await cases.LiveCaseIdsAsync(projectId, stored.AllCaseIds(), cancellationToken));
        return validated switch
        {
            PlanEdit.Outcome.Valid valid => await creates.WriteAsync(
                userId,
                projectId,
                valid.Edit,
                source.EntryCriteria,
                source.ExitCriteria,
                idempotencyKey,
                clonedFrom: source,
                cancellationToken),
            PlanEdit.Outcome.Invalid invalid => new PlanWrite.Invalid(invalid.Errors),
            _ => throw new InvalidOperationException("Unknown plan validation outcome."),
        };
    }

    /// <summary>The source as a request under the new name, its criteria left out: they travel as the stored JSON.</summary>
    private static PlanWriteBody Derive(TestPlanRow source, PlanScope stored, string? name) =>
        new(
            name,
            source.Description,
            source.MilestoneName,
            source.MilestoneDate,
            [.. stored.SuiteIds],
            [.. stored.CaseIds],
            stored.Tags,
            [.. stored.Sections.Select(section =>
                new PlanSectionBody(section.Name, [.. section.CaseIds], [.. section.SuiteIds], section.Tags))],
            source.ScopeText,
            source.OutOfScopeText,
            EntryCriteria: null,
            ExitCriteria: null);
}

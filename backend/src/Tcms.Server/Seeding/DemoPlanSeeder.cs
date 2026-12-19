using Tcms.Execution.Plans;

namespace Tcms.Server.Seeding;

/// <summary>
/// A project's release test plan, with the scope prose, sections and criteria the plan screens render (the Java
/// <c>DemoExecutionSeeder.seedPlan</c>). The full project's plan is approved.
/// </summary>
public sealed partial class DemoPlanSeeder(
    IDemoStore store,
    IPlanCreateService planCreate,
    IPlanStatusService planStatus,
    TimeProvider time,
    ILogger<DemoPlanSeeder> logger)
{
    /// <returns>The plan, or null when it was refused, which the report carries.</returns>
    public async Task<Guid?> SeedAsync(
        DemoCast cast,
        DemoSeedPlan.ProjectSpec spec,
        Guid projectId,
        string release,
        OrderedDictionary<string, Guid> suiteIds,
        DemoSeedReport report,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(spec);
        ArgumentNullException.ThrowIfNull(suiteIds);
        ArgumentNullException.ThrowIfNull(report);
        store.Forget();
        var outcome = await planCreate.CreateAsync(
            cast.Lead, projectId, BodyOf(release, suiteIds), DemoIdempotency.Key(projectId, "plan", release), cancellationToken);
        Guid? planId = outcome switch
        {
            PlanWrite.Created created => created.View.Id,
            PlanWrite.Replayed replayed => replayed.View.Id,
            _ => null,
        };
        if (planId is not { } id)
        {
            var why = outcome is PlanWrite.Invalid invalid ? $"Invalid {DemoRefusals.Fields(invalid.Errors)}" : outcome.GetType().Name;
            var refusal = $"Plan for {release} was refused: {why}";
            LogRefused(refusal);
            report.Refusal(DemoElement.Plan, refusal);
            return null;
        }

        if (spec.Depth == DemoSeedPlan.Depth.Full)
        {
            await MoveAsync(cast, projectId, id, "IN_REVIEW", cancellationToken);
            await MoveAsync(cast, projectId, id, "APPROVED", cancellationToken);
        }

        return id;
    }

    private async Task MoveAsync(DemoCast cast, Guid projectId, Guid planId, string status, CancellationToken cancellationToken)
    {
        store.Forget();
        await planStatus.SetStatusAsync(cast.Lead, projectId, planId, new PlanStatusBody(status), cancellationToken);
    }

    private PlanWriteBody BodyOf(string release, OrderedDictionary<string, Guid> suiteIds) =>
        new(
            $"{release} release test plan",
            $"What we will test before {release} ships, and what we will not.",
            release,
            DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime).AddDays(21),
            [.. suiteIds.Values],
            [],
            [],
            [.. suiteIds.Select(suite => new PlanSectionBody(suite.Key, [], [suite.Value], []))],
            "Everything a customer can reach from the storefront, on the two browsers that carry 94% of our traffic.",
            "Back-office tooling, and the partner API — both covered by their own plans, both out of scope here.",
            [new CriterionBody("cases_approved", ">=", 90.0, "At least 90% of the cases in scope are approved.")],
            [
                new CriterionBody("pass_rate", ">=", 95.0, "Pass rate at or above 95%."),
                new CriterionBody("open_critical", "=", 0.0, "No open critical defects."),
            ]);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Demo seed: {Refusal}")]
    private partial void LogRefused(string refusal);
}

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The fixture of the Java <c>AggregateExecutionCrossCheckTest</c>: one plan scoping five cases by name and eight recorded
/// executions of them in two runs. TC-1 failed then passed, TC-2 passed then failed, TC-3 blocked once, TC-4 passed once,
/// TC-6 blocked then passed — the one that makes oldest-wins and newest-wins count differently.
/// </summary>
public sealed class AggregateCrossCheckSeeder(Seed seed)
{
    private readonly ReportingSeeder reporting = new(seed);

    public async Task<AggregateCrossCheckWorld> SeedAsync(CancellationToken cancellationToken)
    {
        var acme = await reporting.ProjectAsync("AERC", cancellationToken);
        var lead = await seed.LabelledAccountAsync("aggregate-lead", cancellationToken);
        await seed.MembershipAsync(acme.Company, lead, "Aggregate", MembershipState.Active, cancellationToken);
        await seed.ProjectGrantAsync(acme.Company, RoleIds.TestLead, lead, acme.Project, cancellationToken);
        var billing = await reporting.SuiteAsync(acme, 1, "Billing", cancellationToken);
        var checkout = await reporting.SuiteAsync(acme, 2, "Checkout", cancellationToken);

        var recovered = await reporting.CaseAsync(acme, 1, billing, cancellationToken);
        var regressed = await reporting.CaseAsync(acme, 2, billing, cancellationToken);
        var blocked = await reporting.CaseAsync(acme, 3, checkout, cancellationToken);
        var steady = await reporting.CaseAsync(acme, 4, checkout, cancellationToken);
        var unblocked = await reporting.CaseAsync(acme, 6, checkout, cancellationToken);

        var plan = await seed.PlanAsync(acme.Company, acme.Project, new PlanRow("TP-1", 1, "Cross-check plan"), cancellationToken);
        Guid[] scoped = [recovered, regressed, blocked, steady, unblocked];
        foreach (var caseId in scoped)
        {
            await seed.PlanScopeItemAsync(acme.Company, plan, new PlanScopeRow(CaseId: caseId), cancellationToken);
        }

        var runOne = await reporting.RunAsync(acme, 1, plan, cancellationToken);
        var runTwo = await reporting.RunAsync(acme, 2, plan, cancellationToken);
        ResultRow[] results =
        [
            new(runOne, recovered, "Failed", At(1, 1)),
            new(runOne, regressed, "Passed", At(1, 2)),
            new(runOne, blocked, "Blocked", At(1, 3)),
            new(runTwo, recovered, "Passed", At(2, 4)),
            new(runTwo, regressed, "Failed", At(2, 5)),
            new(runOne, steady, "Passed", At(2, 6)),
            new(runOne, unblocked, "Blocked", At(2, 7)),
            new(runTwo, unblocked, "Passed", At(2, 8)),
        ];
        foreach (var result in results)
        {
            await reporting.ResultAsync(acme, result, cancellationToken);
        }

        return new AggregateCrossCheckWorld { Acme = acme, Lead = lead, Plan = plan, RunOne = runOne, Checkout = checkout };
    }

    /// <summary>TC-5, added to the plan's scope and opened in a run with no result: a row the fact log never sees.</summary>
    public async Task AddUnrecordedExecutionAsync(AggregateCrossCheckWorld world, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(world);
        var untouched = await reporting.CaseAsync(world.Acme, 5, world.Checkout, cancellationToken);
        await seed.PlanScopeItemAsync(world.Acme.Company, world.Plan, new PlanScopeRow(CaseId: untouched), cancellationToken);
        await reporting.ResultAsync(world.Acme, new ResultRow(world.RunOne, untouched, null, null), cancellationToken);
    }

    // Distinct to the second, so no execution-id tiebreak is ever consulted.
    private static DateTimeOffset At(int day, int second) => new(2026, 3, day, 9, 0, second, TimeSpan.Zero);
}

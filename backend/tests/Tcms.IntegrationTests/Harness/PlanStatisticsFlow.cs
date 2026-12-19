using System.Net;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The plans and cases of the statistics fixture. <c>Plan</c> is scoped to the Payments suite (which claims cases A, C and D by
/// tag) and case B by name; <c>MobilePlan</c> is the sibling project's; <c>UntouchedPlan</c> is scoped and never run;
/// <c>EmptyPlan</c> has no scope. Case D is authored after every run exists.
/// </summary>
public sealed record StatisticsSheet(
    Guid Plan, Guid MobilePlan, Guid UntouchedPlan, Guid EmptyPlan, Guid CaseA, Guid CaseB, Guid CaseC, Guid CaseD);

/// <summary>
/// Four runs and five recorded verdicts, shaped so that no two aggregation policies agree (plan 028 Q4): case A is failed, then
/// passed, then blocked on Safari; case B passes twice, on two configurations; case C is in every checklist and recorded in none;
/// the fourth run is opened and never recorded.
/// </summary>
public sealed class PlanStatisticsFlow(ApiClient api, Seed seed, RunProbe probe, CancellationToken cancellationToken)
{
    public async Task<StatisticsSheet> BuildAsync(PlanWorld world, PlanSuites suites, string lead, string engineer, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(suites);
        var authoring = new PlanFlow(api, cancellationToken);
        var results = new ResultFlow(api, probe, cancellationToken);
        var acme = world.Acme;
        var banking = world.Banking;

        var caseA = await authoring.CaseAsync(lead, banking, suites.Refunds, "Refund the whole captured amount");
        var caseB = await authoring.CaseAsync(lead, banking, suites.Spare, "Partial refund rounds correctly");
        var caseC = await authoring.CaseAsync(lead, banking, suites.Refunds, "Refund a disputed charge");
        await seed.CaseTagAsync(acme, caseA, "refunds", cancellationToken);
        await seed.CaseTagAsync(acme, caseC, "refunds", cancellationToken);

        var plan = await authoring.PlanAsync(lead, banking, "Release 4.3", [suites.Payments], [caseB]);
        var mobilePlan = await authoring.PlanAsync(lead, world.Mobile, "Mobile 1.0", [suites.Mobile]);
        var untouchedPlan = await authoring.PlanAsync(lead, banking, "Release 4.4", [suites.Payments]);
        var emptyPlan = await authoring.PlanAsync(lead, banking, "Nothing chosen yet");
        // One criterion the endpoint can evaluate and one it cannot, so "met" is a narrowing and not the number of criteria.
        var criteria = new CaseBody()
            .With("name", "Release 4.3")
            .With("exitCriteria", new[]
            {
                PlanBodies.Criterion("coverage", ">=", 0, null),
                PlanBodies.Criterion("open_critical", "<=", 0, null),
            });
        await api.Plans(lead).UpdateJsonAsync(banking, plan, criteria, null, HttpStatusCode.OK, cancellationToken);

        var defaultConfiguration = await probe.DefaultConfigurationAsync(acme, banking, cancellationToken);
        var safari = await seed.ConfigurationAsync(acme, banking, "Safari", """{"browser":"Safari"}""", cancellationToken);

        var first = await results.RunAsync(lead, banking, Run("Nightly 1", plan, defaultConfiguration));
        await results.RecordAsync(engineer, acme, banking, first, caseA, "FAILED");
        await results.RecordAsync(engineer, acme, banking, first, caseB, "PASSED");
        await seed.RunExecutedAtAsync(acme, first, now.AddDays(-3), cancellationToken);

        var second = await results.RunAsync(lead, banking, Run("Re-run of failures", plan, defaultConfiguration));
        await results.RecordAsync(engineer, acme, banking, second, caseA, "PASSED");
        await seed.RunExecutedAtAsync(acme, second, now.AddDays(-2), cancellationToken);

        var third = await results.RunAsync(lead, banking, Run("Second environment", plan, safari));
        await results.RecordAsync(engineer, acme, banking, third, caseA, "BLOCKED");
        await results.RecordAsync(engineer, acme, banking, third, caseB, "PASSED");
        await seed.RunExecutedAtAsync(acme, third, now.AddDays(-1), cancellationToken);

        await results.RunAsync(lead, banking, Run("Opened, not started", plan, defaultConfiguration));

        var caseD = await authoring.CaseAsync(lead, banking, suites.Refunds, "Refund a partially shipped order");
        await seed.CaseTagAsync(acme, caseD, "refunds", cancellationToken);

        return new StatisticsSheet(plan, mobilePlan, untouchedPlan, emptyPlan, caseA, caseB, caseC, caseD);
    }

    private static CaseBody Run(string name, Guid planId, Guid configurationId) =>
        RunBodies.FromPlan(name, planId).With("configurationId", configurationId);
}

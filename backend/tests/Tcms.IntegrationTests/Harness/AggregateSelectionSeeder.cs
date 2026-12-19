namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Eight recorded executions over six cases, two plans, two configurations and two runs in no plan — the fixture of the Java
/// <c>AggregateSelectionTest</c>. Billing (path <c>s1</c>) holds TC-1 (Payments), TC-2 (Refunds) and TC-3 (both); Checkout
/// (<c>s2</c>) holds TC-4 (no feature), TC-5 (Retest then Passed) and TC-6 (one result with no time).
/// </summary>
public sealed class AggregateSelectionSeeder(Seed seed)
{
    private static readonly DateTimeOffset March = new(2026, 3, 10, 9, 0, 1, TimeSpan.Zero);
    private static readonly DateTimeOffset MarchLater = new(2026, 3, 10, 9, 0, 2, TimeSpan.Zero);
    private static readonly DateTimeOffset June = new(2026, 6, 10, 9, 0, 3, TimeSpan.Zero);
    private static readonly DateTimeOffset JuneLater = new(2026, 6, 10, 9, 0, 4, TimeSpan.Zero);
    private static readonly DateTimeOffset JuneLatest = new(2026, 6, 10, 9, 0, 5, TimeSpan.Zero);

    private readonly ReportingSeeder reporting = new(seed);

    public async Task<AggregateSelectionWorld> SeedAsync(CancellationToken cancellationToken)
    {
        var acme = await reporting.ProjectAsync("AESL", cancellationToken);
        var firefox = await seed.ConfigurationAsync(acme.Company, acme.Project, "Firefox", "{}", cancellationToken);
        var billing = await reporting.SuiteAsync(acme, 1, "Billing", cancellationToken);
        var checkout = await reporting.SuiteAsync(acme, 2, "Checkout", cancellationToken);
        var payments = await seed.FeatureValueAsync(
            acme.Company, acme.Project, null, "Payments", "payments", null, 0, false, cancellationToken);
        var refunds = await seed.FeatureValueAsync(
            acme.Company, acme.Project, null, "Refunds", "refunds", null, 1, false, cancellationToken);

        var payCase = await reporting.CaseAsync(acme, 1, billing, cancellationToken);
        var refundCase = await reporting.CaseAsync(acme, 2, billing, cancellationToken);
        var bothCase = await reporting.CaseAsync(acme, 3, billing, cancellationToken);
        var unclassifiedCase = await reporting.CaseAsync(acme, 4, checkout, cancellationToken);
        var retestedCase = await reporting.CaseAsync(acme, 5, checkout, cancellationToken);
        var undatedCase = await reporting.CaseAsync(acme, 6, checkout, cancellationToken);
        await seed.CaseClassifiedAsync(acme.Company, payCase, payments, cancellationToken);
        await seed.CaseClassifiedAsync(acme.Company, refundCase, refunds, cancellationToken);
        await seed.CaseClassifiedAsync(acme.Company, bothCase, payments, cancellationToken);
        await seed.CaseClassifiedAsync(acme.Company, bothCase, refunds, cancellationToken);

        var planA = await seed.PlanAsync(acme.Company, acme.Project, new PlanRow("TP-1", 1, "Plan A"), cancellationToken);
        var planB = await seed.PlanAsync(acme.Company, acme.Project, new PlanRow("TP-2", 2, "Plan B"), cancellationToken);
        var runADefault = await reporting.RunAsync(acme, 1, planA, cancellationToken);
        var runAOther = await reporting.RunAsync(acme, 2, planA, cancellationToken);
        await seed.RunConfigurationAsync(acme.Company, runAOther, firefox, cancellationToken);
        var runB = await reporting.RunAsync(acme, 3, planB, cancellationToken);
        var runAdHoc = await reporting.RunAsync(acme, 4, null, cancellationToken);
        var runAdHocLater = await reporting.RunAsync(acme, 5, null, cancellationToken);

        ResultRow[] results =
        [
            new(runADefault, payCase, "Failed", March),
            new(runADefault, refundCase, "Passed", MarchLater),
            new(runAOther, payCase, "Passed", June),
            new(runB, bothCase, "Failed", JuneLater),
            new(runB, unclassifiedCase, "Failed", JuneLatest),
            new(runAdHoc, retestedCase, "Retest", March),
            new(runAdHocLater, retestedCase, "Passed", MarchLater),
            new(runAdHoc, undatedCase, "Passed", null),
        ];
        foreach (var result in results)
        {
            await reporting.ResultAsync(acme, result, cancellationToken);
        }

        return new AggregateSelectionWorld
        {
            Acme = acme,
            PlanA = planA,
            PlanB = planB,
            Firefox = firefox,
            Payments = payments,
            Refunds = refunds,
        };
    }
}

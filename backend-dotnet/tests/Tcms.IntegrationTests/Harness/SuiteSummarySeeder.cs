namespace Tcms.IntegrationTests.Harness;

public sealed class SuiteSummarySeeder(Seed seed)
{
    public static readonly DateTimeOffset ExecutedAt = new(2026, 3, 1, 9, 15, 0, TimeSpan.Zero);

    private readonly ReportingSeeder reporting = new(seed);

    public async Task<SuiteSummaryWorld> SeedAsync(CancellationToken cancellationToken)
    {
        var acme = await reporting.ProjectAsync("SRAC", cancellationToken);
        var umbra = await reporting.ProjectAsync("SRUM", cancellationToken);
        var tagged = await reporting.SuiteAsync(acme, 1, "Smoke", cancellationToken);
        var filed = await reporting.SuiteAsync(acme, 2, "Checkout", cancellationToken);

        var passA = await reporting.CaseAsync(acme, 1, filed, cancellationToken);
        var passB = await reporting.CaseAsync(acme, 2, null, cancellationToken);
        var fail = await reporting.CaseAsync(acme, 3, null, cancellationToken);
        var fourth = await reporting.CaseAsync(acme, 4, null, cancellationToken);
        var unrun = await reporting.CaseAsync(acme, 5, filed, cancellationToken);

        await seed.SuiteTagRuleAsync(acme.Company, tagged, "smoke", cancellationToken);
        await seed.CaseTagAsync(acme.Company, passA, "smoke", cancellationToken);
        await seed.CaseTagAsync(acme.Company, passB, "smoke", cancellationToken);
        await seed.CaseTagAsync(acme.Company, fail, "smoke", cancellationToken);

        var run = await reporting.RunAsync(acme, 1, null, cancellationToken);
        await reporting.ResultAsync(acme, new ResultRow(run, passA, "Passed", ExecutedAt), cancellationToken);
        await reporting.ResultAsync(acme, new ResultRow(run, passB, "Passed", ExecutedAt), cancellationToken);
        await reporting.ResultAsync(acme, new ResultRow(run, fail, "Failed", ExecutedAt), cancellationToken);
        await reporting.ResultAsync(acme, new ResultRow(run, fourth, "Passed", ExecutedAt), cancellationToken);
        await reporting.ResultAsync(acme, new ResultRow(run, unrun, null, null), cancellationToken);

        var umbraSuite = await reporting.SuiteAsync(umbra, 1, "Root", cancellationToken);
        var foreign = await reporting.CaseAsync(umbra, 1, umbraSuite, cancellationToken);
        var umbraRun = await reporting.RunAsync(umbra, 1, null, cancellationToken);
        await reporting.ResultAsync(umbra, new ResultRow(umbraRun, foreign, "Passed", ExecutedAt), cancellationToken);

        return new SuiteSummaryWorld
        {
            Acme = acme,
            Umbra = umbra,
            TaggedSuite = tagged,
            FiledSuite = filed,
            Run = run,
            CasePassA = passA,
            CasePassB = passB,
            CaseFail = fail,
            CaseFourth = fourth,
            CaseUnrun = unrun,
        };
    }
}

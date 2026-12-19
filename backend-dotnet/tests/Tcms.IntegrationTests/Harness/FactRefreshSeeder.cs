namespace Tcms.IntegrationTests.Harness;

public sealed class FactRefreshSeeder(Seed seed)
{
    /// <summary>A fixed instant, whole seconds, so <c>executed_at</c> is assertable exactly.</summary>
    public static readonly DateTimeOffset ExecutedAt = new(2026, 3, 1, 9, 15, 0, TimeSpan.Zero);

    private readonly ReportingSeeder reporting = new(seed);

    public async Task<FactRefreshWorld> SeedAsync(CancellationToken cancellationToken)
    {
        var acme = await reporting.ProjectAsync("RFAC", cancellationToken);
        var umbra = await reporting.ProjectAsync("RFUM", cancellationToken);
        var billing = await FeatureAsync(acme, "Billing", 0, cancellationToken);
        var search = await FeatureAsync(acme, "Search", 1, cancellationToken);
        var later = await FeatureAsync(acme, "Reporting", 2, cancellationToken);
        var suite = await reporting.SuiteAsync(acme, 1, "Root", cancellationToken);
        var otherSuite = await reporting.SuiteAsync(acme, 2, "Elsewhere", cancellationToken);

        var rich = await reporting.CaseAsync(
            acme, new CaseRow("TC-1", 1, "Case TC-1") { SuiteId = suite, Automation = "AUTOMATED" }, cancellationToken);
        var planned = await reporting.CaseAsync(acme, 2, suite, cancellationToken);
        var moved = await reporting.CaseAsync(acme, 3, suite, cancellationToken);
        var amended = await reporting.CaseAsync(acme, 4, suite, cancellationToken);
        var removed = await reporting.CaseAsync(acme, 5, suite, cancellationToken);
        var unfiled = await reporting.CaseAsync(acme, 6, null, cancellationToken);

        await seed.CaseClassifiedByNameAsync(acme.Company, rich, "test_type", "Performance", cancellationToken);
        await seed.CaseClassifiedByNameAsync(acme.Company, rich, "test_level", "API", cancellationToken);
        await seed.CaseClassifiedAsync(acme.Company, rich, billing, cancellationToken);
        await seed.CaseClassifiedAsync(acme.Company, rich, search, cancellationToken);
        await seed.CaseClassifiedAsync(acme.Company, moved, billing, cancellationToken);

        var run = await reporting.RunAsync(acme, 1, null, cancellationToken);
        await reporting.ResultAsync(acme, new ResultRow(run, rich, "Passed", ExecutedAt) { DurationMs = 4200 }, cancellationToken);
        await reporting.ResultAsync(acme, new ResultRow(run, planned, null, null), cancellationToken);
        await reporting.ResultAsync(acme, new ResultRow(run, moved, "Passed", ExecutedAt), cancellationToken);
        await reporting.ResultAsync(acme, new ResultRow(run, amended, "Passed", ExecutedAt), cancellationToken);
        await reporting.ResultAsync(acme, new ResultRow(run, removed, "Failed", ExecutedAt), cancellationToken);
        await reporting.ResultAsync(acme, new ResultRow(run, unfiled, "Passed", ExecutedAt), cancellationToken);

        var umbraSuite = await reporting.SuiteAsync(umbra, 1, "Root", cancellationToken);
        var foreign = await reporting.CaseAsync(umbra, 1, umbraSuite, cancellationToken);
        var umbraRun = await reporting.RunAsync(umbra, 1, null, cancellationToken);
        await reporting.ResultAsync(umbra, new ResultRow(umbraRun, foreign, "Passed", ExecutedAt), cancellationToken);

        return new FactRefreshWorld
        {
            Acme = acme,
            Umbra = umbra,
            Suite = suite,
            OtherSuite = otherSuite,
            Run = run,
            Rich = rich,
            Planned = planned,
            Moved = moved,
            Amended = amended,
            Removed = removed,
            Unfiled = unfiled,
            Foreign = foreign,
            Billing = billing,
            Search = search,
            Later = later,
        };
    }

    private Task<Guid> FeatureAsync(ReportingProject at, string name, int position, CancellationToken cancellationToken) =>
        seed.FeatureValueAsync(
            at.Company, at.Project, null, name, $"f{position}", null, position, false, cancellationToken);
}

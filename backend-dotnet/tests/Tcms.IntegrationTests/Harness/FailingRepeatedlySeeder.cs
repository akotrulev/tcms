namespace Tcms.IntegrationTests.Harness;

public sealed class FailingRepeatedlySeeder(Seed seed)
{
    /// <summary>The oldest run's instant; each later run is a day after the one before, so "newest" is unambiguous.</summary>
    public static readonly DateTimeOffset Base = new(2026, 2, 1, 8, 0, 0, TimeSpan.Zero);

    private readonly ReportingSeeder reporting = new(seed);

    public async Task<FailingRepeatedlyWorld> SeedAsync(CancellationToken cancellationToken)
    {
        var acme = await reporting.ProjectAsync("FRAC", cancellationToken);
        var umbra = await reporting.ProjectAsync("FRUM", cancellationToken);
        var suite = await reporting.SuiteAsync(acme, 1, "Root", cancellationToken);

        var thrice = await reporting.CaseAsync(acme, 1, suite, cancellationToken);
        var twice = await reporting.CaseAsync(acme, 2, suite, cancellationToken);
        var recovered = await reporting.CaseAsync(acme, 3, suite, cancellationToken);
        var blocked = await reporting.CaseAsync(acme, 4, suite, cancellationToken);
        var deep = await reporting.CaseAsync(acme, 5, suite, cancellationToken);
        var untouched = await reporting.CaseAsync(acme, 6, suite, cancellationToken);
        var removed = await reporting.CaseAsync(
            acme, new CaseRow("TC-7", 7, "Case TC-7") { SuiteId = suite, Deleted = true }, cancellationToken);

        List<Guid> runs = [];
        for (var number = 1; number <= 4; number++)
        {
            runs.Add(await reporting.RunAsync(acme, number, null, cancellationToken));
        }

        await ResultsAsync(acme, runs, thrice, [null, "Failed", "Failed", "Failed"], cancellationToken);
        await ResultsAsync(acme, runs, twice, [null, null, "Failed", "Failed"], cancellationToken);
        await ResultsAsync(acme, runs, recovered, [null, "Failed", "Failed", "Passed"], cancellationToken);
        await ResultsAsync(acme, runs, blocked, [null, "Blocked", "Blocked", "Blocked"], cancellationToken);
        await ResultsAsync(acme, runs, deep, ["Passed", "Failed", "Failed", "Failed"], cancellationToken);
        await ResultsAsync(acme, runs, removed, [null, "Failed", "Failed", "Failed"], cancellationToken);

        var umbraSuite = await reporting.SuiteAsync(umbra, 1, "Root", cancellationToken);
        var foreign = await reporting.CaseAsync(umbra, 1, umbraSuite, cancellationToken);
        var umbraRun = await reporting.RunAsync(umbra, 1, null, cancellationToken);
        await reporting.ResultAsync(umbra, new ResultRow(umbraRun, foreign, "Failed", Base), cancellationToken);

        return new FailingRepeatedlyWorld
        {
            Acme = acme,
            Umbra = umbra,
            Runs = runs,
            Thrice = thrice,
            Twice = twice,
            Recovered = recovered,
            Blocked = blocked,
            Deep = deep,
            Untouched = untouched,
            Removed = removed,
            Foreign = foreign,
        };
    }

    // One status per run, oldest first; a null is a run the case was not in.
    private async Task ResultsAsync(
        ReportingProject at, IReadOnlyList<Guid> runs, Guid caseId, string?[] statuses, CancellationToken cancellationToken)
    {
        for (var index = 0; index < statuses.Length; index++)
        {
            if (statuses[index] is { } status)
            {
                await reporting.ResultAsync(
                    at, new ResultRow(runs[index], caseId, status, Base.AddDays(index)), cancellationToken);
            }
        }
    }
}

namespace Tcms.IntegrationTests.Harness;

/// <param name="now">The clock the refresh reads: the window is measured back from it, so the fixture is dated from it too.</param>
public sealed class FlakeScoreSeeder(Seed seed, DateTimeOffset now)
{
    private const int RunCount = 10;

    private readonly ReportingSeeder reporting = new(seed);
    private readonly DateTimeOffset start = now.AddDays(-30);

    public async Task<FlakeScoreWorld> SeedAsync(CancellationToken cancellationToken)
    {
        var acme = await reporting.ProjectAsync("FKAC", cancellationToken);
        var umbra = await reporting.ProjectAsync("FKUM", cancellationToken);
        var quarantiner = await seed.UserAsync(cancellationToken);
        var firefox = await seed.ConfigurationAsync(acme.Company, acme.Project, "Firefox", "{}", cancellationToken);
        var suite = await reporting.SuiteAsync(acme, 1, "Root", cancellationToken);

        var flapper = await reporting.CaseAsync(acme, 1, suite, cancellationToken);
        var stable = await reporting.CaseAsync(acme, 2, suite, cancellationToken);
        var interrupted = await reporting.CaseAsync(acme, 3, suite, cancellationToken);
        var edited = await reporting.CaseAsync(acme, 4, suite, cancellationToken);
        var browserSpecific = await reporting.CaseAsync(acme, 5, suite, cancellationToken);
        var thin = await reporting.CaseAsync(acme, 6, suite, cancellationToken);
        var untouched = await reporting.CaseAsync(acme, 7, suite, cancellationToken);
        var removed = await reporting.CaseAsync(
            acme, new CaseRow("TC-8", 8, "Case TC-8") { SuiteId = suite, Deleted = true }, cancellationToken);
        await reporting.VersionAsync(acme, edited, 2, cancellationToken);

        List<Guid> runs = [];
        List<Guid> firefoxRuns = [];
        for (var index = 0; index < RunCount; index++)
        {
            runs.Add(await reporting.RunAsync(acme, index + 1, null, cancellationToken));
            var onFirefox = await reporting.RunAsync(acme, 50 + index, null, cancellationToken);
            await seed.RunConfigurationAsync(acme.Company, onFirefox, firefox, cancellationToken);
            firefoxRuns.Add(onFirefox);
        }

        string[] alternating =
            ["Passed", "Failed", "Passed", "Failed", "Passed", "Failed", "Passed", "Failed", "Passed", "Failed"];
        string[] green = [.. Enumerable.Repeat("Passed", RunCount)];
        string[] blockedBetween =
            ["Passed", "Blocked", "Passed", "Blocked", "Passed", "Blocked", "Passed", "Blocked", "Passed", "Blocked"];

        await ResultsAsync(acme, runs, flapper, 1, alternating, cancellationToken);
        await ResultsAsync(acme, runs, stable, 1, green, cancellationToken);
        await ResultsAsync(acme, runs, interrupted, 1, blockedBetween, cancellationToken);
        await ResultsAsync(acme, runs, removed, 1, alternating, cancellationToken);
        await ResultsAsync(acme, runs, thin, 1, ["Passed", "Failed", "Passed"], cancellationToken);
        await ResultsAsync(acme, runs[..5], edited, 1, green[..5], cancellationToken);
        await ResultsAsync(acme, runs[5..], edited, 2, [.. Enumerable.Repeat("Failed", 5)], cancellationToken);
        await ResultsAsync(acme, runs, browserSpecific, 1, green, cancellationToken);
        await ResultsAsync(acme, firefoxRuns, browserSpecific, 1, [.. Enumerable.Repeat("Failed", RunCount)], cancellationToken);

        var umbraSuite = await reporting.SuiteAsync(umbra, 1, "Root", cancellationToken);
        var foreign = await reporting.CaseAsync(umbra, 1, umbraSuite, cancellationToken);
        var umbraRun = await reporting.RunAsync(umbra, 1, null, cancellationToken);
        await reporting.ResultAsync(umbra, new ResultRow(umbraRun, foreign, "Failed", start), cancellationToken);

        return new FlakeScoreWorld
        {
            Acme = acme,
            Umbra = umbra,
            Base = start,
            Quarantiner = quarantiner,
            Flapper = flapper,
            Stable = stable,
            Interrupted = interrupted,
            Edited = edited,
            BrowserSpecific = browserSpecific,
            Thin = thin,
            Untouched = untouched,
            Removed = removed,
            Foreign = foreign,
        };
    }

    // One result per run, oldest first and a day apart; a shorter list of statuses simply stops early.
    private async Task ResultsAsync(
        ReportingProject at,
        List<Guid> runs,
        Guid caseId,
        int versionNo,
        string[] statuses,
        CancellationToken cancellationToken)
    {
        for (var index = 0; index < statuses.Length; index++)
        {
            await reporting.ResultAsync(
                at,
                new ResultRow(runs[index], caseId, statuses[index], start.AddDays(index)) { VersionNo = versionNo },
                cancellationToken);
        }
    }
}

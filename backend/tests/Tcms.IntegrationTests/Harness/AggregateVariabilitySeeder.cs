namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The fixture of the Java <c>AggregateVariabilityTest</c>, eleven executions over six cases: TC-1 failed then passed (one
/// configuration, one version), TC-2 failed on the default configuration and passed on Firefox, TC-3 failed at v1 and passed
/// at v2, TC-4 blocked then passed, TC-5 passed once, TC-6 failed twice. Every second attempt is on 2026-05-02.
/// </summary>
public sealed class AggregateVariabilitySeeder(Seed seed)
{
    private readonly ReportingSeeder reporting = new(seed);

    public async Task<AggregateVariabilityWorld> SeedAsync(CancellationToken cancellationToken)
    {
        var acme = await reporting.ProjectAsync("AVAR", cancellationToken);
        var quarantiner = await seed.UserAsync(cancellationToken);
        var firefox = await seed.ConfigurationAsync(acme.Company, acme.Project, "Firefox", "{}", cancellationToken);
        var billing = await reporting.SuiteAsync(acme, 1, "Billing", cancellationToken);

        var flaky = await CaseAsync(acme, 1, billing, "MANUAL", cancellationToken);
        var configSplit = await CaseAsync(acme, 2, billing, "AUTOMATED", cancellationToken);
        var versionSplit = await CaseAsync(acme, 3, billing, "AUTOMATED", cancellationToken);
        var blockedThenPassed = await CaseAsync(acme, 4, billing, "MANUAL", cancellationToken);
        var steady = await CaseAsync(acme, 5, billing, "MANUAL", cancellationToken);
        var alwaysFailing = await CaseAsync(acme, 6, billing, "AUTOMATED", cancellationToken);
        await reporting.VersionAsync(acme, versionSplit, 2, cancellationToken);

        var runOne = await reporting.RunAsync(acme, 1, null, cancellationToken);
        var runTwo = await reporting.RunAsync(acme, 2, null, cancellationToken);
        var runIngested = await reporting.RunAsync(acme, 3, null, cancellationToken);
        await seed.RunConfigurationAsync(acme.Company, runIngested, firefox, cancellationToken);
        await seed.RunSourceAsync(acme.Company, runIngested, "INGESTED", cancellationToken);

        ResultRow[] results =
        [
            new(runOne, flaky, "Failed", At(1, 1)),
            new(runOne, configSplit, "Failed", At(1, 2)),
            new(runOne, versionSplit, "Failed", At(1, 3)),
            new(runOne, blockedThenPassed, "Blocked", At(1, 4)),
            new(runTwo, flaky, "Passed", At(2, 5)),
            new(runIngested, configSplit, "Passed", At(2, 6)),
            new(runTwo, versionSplit, "Passed", At(2, 7)) { VersionNo = 2 },
            new(runTwo, blockedThenPassed, "Passed", At(2, 8)),
            new(runOne, steady, "Passed", At(2, 9)),
            new(runOne, alwaysFailing, "Failed", At(2, 10)),
            new(runTwo, alwaysFailing, "Failed", At(2, 11)),
        ];
        foreach (var result in results)
        {
            await reporting.ResultAsync(acme, result, cancellationToken);
        }

        return new AggregateVariabilityWorld { Acme = acme, AlwaysFailing = alwaysFailing, Quarantiner = quarantiner };
    }

    // Distinct to the second, so no execution-id tiebreak is ever consulted.
    private static DateTimeOffset At(int day, int second) => new(2026, 5, day, 9, 0, second, TimeSpan.Zero);

    private Task<Guid> CaseAsync(
        ReportingProject at, long number, Guid suiteId, string automation, CancellationToken cancellationToken) =>
        reporting.CaseAsync(
            at, new CaseRow($"TC-{number}", number, $"Case TC-{number}") { SuiteId = suiteId, Automation = automation },
            cancellationToken);
}

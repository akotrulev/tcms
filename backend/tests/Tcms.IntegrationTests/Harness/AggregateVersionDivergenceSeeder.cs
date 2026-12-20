namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The fixture of the Java <c>AggregateVersionDivergenceTest</c>, eleven executions over five cases: TC-1 failed at v1 and
/// passed at v2, TC-2 failed at both, TC-3 failed at v1 and v2 and passed at v3, TC-4 passed twice at v1, TC-5 failed at v1 on
/// the default configuration and passed at v2 on Firefox. Every later version is executed on 2026-05-02.
/// </summary>
public sealed class AggregateVersionDivergenceSeeder(Seed seed)
{
    private readonly ReportingSeeder reporting = new(seed);

    public async Task<ReportingProject> SeedAsync(CancellationToken cancellationToken)
    {
        var acme = await reporting.ProjectAsync("AVER", cancellationToken);
        var firefox = await seed.ConfigurationAsync(acme.Company, acme.Project, "Firefox", "{}", cancellationToken);
        var billing = await reporting.SuiteAsync(acme, 1, "Billing", cancellationToken);

        var rewritten = await reporting.CaseAsync(acme, 1, billing, cancellationToken);
        var stillFailing = await reporting.CaseAsync(acme, 2, billing, cancellationToken);
        var threeVersions = await reporting.CaseAsync(acme, 3, billing, cancellationToken);
        var steady = await reporting.CaseAsync(acme, 4, billing, cancellationToken);
        var perConfig = await reporting.CaseAsync(acme, 5, billing, cancellationToken);
        await reporting.VersionAsync(acme, rewritten, 2, cancellationToken);
        await reporting.VersionAsync(acme, stillFailing, 2, cancellationToken);
        await reporting.VersionAsync(acme, threeVersions, 2, cancellationToken);
        await reporting.VersionAsync(acme, threeVersions, 3, cancellationToken);
        await reporting.VersionAsync(acme, perConfig, 2, cancellationToken);

        var runOne = await reporting.RunAsync(acme, 1, null, cancellationToken);
        var runTwo = await reporting.RunAsync(acme, 2, null, cancellationToken);
        var runThree = await reporting.RunAsync(acme, 3, null, cancellationToken);
        var runFirefox = await reporting.RunAsync(acme, 4, null, cancellationToken);
        await seed.RunConfigurationAsync(acme.Company, runFirefox, firefox, cancellationToken);

        ResultRow[] results =
        [
            new(runOne, rewritten, "Failed", At(1, 1)),
            new(runOne, stillFailing, "Failed", At(1, 2)),
            new(runOne, threeVersions, "Failed", At(1, 3)),
            new(runOne, steady, "Passed", At(1, 4)),
            new(runOne, perConfig, "Failed", At(1, 5)),
            new(runTwo, rewritten, "Passed", At(2, 6)) { VersionNo = 2 },
            new(runTwo, stillFailing, "Failed", At(2, 7)) { VersionNo = 2 },
            new(runTwo, threeVersions, "Failed", At(2, 8)) { VersionNo = 2 },
            new(runThree, threeVersions, "Passed", At(2, 9)) { VersionNo = 3 },
            new(runTwo, steady, "Passed", At(2, 10)),
            new(runFirefox, perConfig, "Passed", At(2, 11)) { VersionNo = 2 },
        ];
        foreach (var result in results)
        {
            await reporting.ResultAsync(acme, result, cancellationToken);
        }

        return acme;
    }

    // Distinct to the second, so no execution-id tiebreak is ever consulted.
    private static DateTimeOffset At(int day, int second) => new(2026, 5, day, 9, 0, second, TimeSpan.Zero);
}

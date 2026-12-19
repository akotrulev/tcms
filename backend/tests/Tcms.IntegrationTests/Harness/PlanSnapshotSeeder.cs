namespace Tcms.IntegrationTests.Harness;

public sealed class PlanSnapshotSeeder(Seed seed, RunProbe runs)
{
    public static readonly DateTimeOffset Early = new(2026, 3, 1, 9, 0, 0, TimeSpan.Zero);

    public static readonly DateTimeOffset Late = new(2026, 3, 2, 9, 0, 0, TimeSpan.Zero);

    private readonly ReportingSeeder reporting = new(seed);

    public async Task<PlanSnapshotWorld> SeedAsync(CancellationToken cancellationToken)
    {
        var acme = await reporting.ProjectAsync("PNAC", cancellationToken);
        var umbra = await reporting.ProjectAsync("PNUM", cancellationToken);
        var defaultConfiguration = await runs.DefaultConfigurationAsync(acme.Company, acme.Project, cancellationToken);
        var secondConfiguration =
            await seed.ConfigurationAsync(acme.Company, acme.Project, "Safari", "{}", cancellationToken);
        var suite = await reporting.SuiteAsync(acme, 1, "Root", cancellationToken);

        var twice = await reporting.CaseAsync(acme, 1, suite, cancellationToken);
        var once = await reporting.CaseAsync(acme, 2, suite, cancellationToken);
        var neverRun = await reporting.CaseAsync(acme, 3, suite, cancellationToken);
        var outOfScope = await reporting.CaseAsync(acme, 4, suite, cancellationToken);

        var plan = await PlanAsync(acme, cancellationToken);
        await seed.PlanScopeItemAsync(acme.Company, plan, new PlanScopeRow(CaseId: twice), cancellationToken);
        await seed.PlanScopeItemAsync(acme.Company, plan, new PlanScopeRow(CaseId: once), cancellationToken);
        await seed.PlanScopeItemAsync(acme.Company, plan, new PlanScopeRow(CaseId: neverRun), cancellationToken);

        var early = await reporting.RunAsync(acme, 1, plan, cancellationToken);
        var late = await reporting.RunAsync(acme, 2, plan, cancellationToken);
        var safari = await reporting.RunAsync(acme, 3, plan, cancellationToken);
        await seed.RunConfigurationAsync(acme.Company, safari, secondConfiguration, cancellationToken);

        await reporting.ResultAsync(acme, new ResultRow(early, twice, "Failed", Early), cancellationToken);
        await reporting.ResultAsync(acme, new ResultRow(late, twice, "Passed", Late), cancellationToken);
        await reporting.ResultAsync(acme, new ResultRow(safari, twice, "Failed", Late), cancellationToken);
        await reporting.ResultAsync(acme, new ResultRow(early, once, "Passed", Early), cancellationToken);
        await reporting.ResultAsync(acme, new ResultRow(early, outOfScope, "Passed", Early), cancellationToken);
        await reporting.ResultAsync(acme, new ResultRow(early, neverRun, null, null), cancellationToken);

        var umbraSuite = await reporting.SuiteAsync(umbra, 1, "Root", cancellationToken);
        var foreign = await reporting.CaseAsync(umbra, 1, umbraSuite, cancellationToken);
        var umbraPlan = await PlanAsync(umbra, cancellationToken);
        await seed.PlanScopeItemAsync(umbra.Company, umbraPlan, new PlanScopeRow(CaseId: foreign), cancellationToken);
        var umbraRun = await reporting.RunAsync(umbra, 1, umbraPlan, cancellationToken);
        await reporting.ResultAsync(umbra, new ResultRow(umbraRun, foreign, "Passed", Early), cancellationToken);

        return new PlanSnapshotWorld
        {
            Acme = acme,
            Umbra = umbra,
            Plan = plan,
            DefaultConfiguration = defaultConfiguration,
            SecondConfiguration = secondConfiguration,
            CaseTwice = twice,
            CaseOnce = once,
            CaseNeverRun = neverRun,
            CaseOutOfScope = outOfScope,
        };
    }

    private Task<Guid> PlanAsync(ReportingProject at, CancellationToken cancellationToken) =>
        seed.PlanAsync(at.Company, at.Project, new PlanRow("TP-1", 1, "Plan snapshot fixture"), cancellationToken);
}

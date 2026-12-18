namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The rollup agreement's one company (plan 028 Q4). <c>Smoke</c> files nothing and claims by the tag <c>smoke</c> the recovered and
/// the tagged case; <c>Checkout</c> files the other two. The plan names all four. The recovered case failed early and passed late,
/// so <c>LATEST</c> and <c>WORST</c> disagree; the planned case is in a run and never recorded.
/// </summary>
public sealed record RollupWorld(
    Guid Company,
    Guid Project,
    Guid User,
    Guid Plan,
    Guid TaggedSuite,
    Guid FiledSuite,
    Guid EarlyRun,
    Guid LateRun,
    Guid RecoveredCase,
    Guid TaggedCase,
    Guid FiledCase,
    Guid PlannedCase,
    Guid Passed,
    Guid Failed);

public sealed class RollupSeeder(Seed seed, RunProbe probe)
{
    public static readonly DateTimeOffset Early = new(2026, 3, 1, 9, 0, 0, TimeSpan.Zero);
    public static readonly DateTimeOffset Late = new(2026, 3, 2, 9, 0, 0, TimeSpan.Zero);

    public async Task<RollupWorld> SeedAsync(CancellationToken cancellationToken)
    {
        var company = await seed.NamedCompanyAsync("Acme", cancellationToken);
        var project = await seed.NamedProjectAsync(company, "RGAC", "Acme Product", cancellationToken);
        await seed.CompanyDefaultsAsync(company, cancellationToken);
        await seed.ProjectDefaultsAsync(company, project, cancellationToken);
        var user = await seed.ActiveMemberAsync(company, "rga", "Agreement", cancellationToken);
        await seed.ProjectGrantAsync(company, RoleIds.TestLead, user, project, cancellationToken);

        var taggedSuite = await seed.SuiteAsync(company, project, new SuiteRow("TS-1", 1, "Smoke", "APPROVED"), cancellationToken);
        var filedSuite = await seed.SuiteAsync(company, project, new SuiteRow("TS-2", 2, "Checkout", "APPROVED"), cancellationToken);
        var recovered = await CaseAsync(company, project, null, 1, cancellationToken);
        var tagged = await CaseAsync(company, project, null, 2, cancellationToken);
        var filed = await CaseAsync(company, project, filedSuite, 3, cancellationToken);
        var planned = await CaseAsync(company, project, filedSuite, 4, cancellationToken);
        await seed.SuiteTagRuleAsync(company, taggedSuite, "smoke", cancellationToken);
        await seed.CaseTagAsync(company, tagged, "smoke", cancellationToken);
        await seed.CaseTagAsync(company, recovered, "smoke", cancellationToken);

        var plan = await seed.PlanAsync(company, project, new PlanRow("TP-1", 1, "Agreement fixture plan"), cancellationToken);
        foreach (var caseId in new[] { recovered, tagged, filed, planned })
        {
            await seed.PlanScopeItemAsync(company, plan, new PlanScopeRow(CaseId: caseId), cancellationToken);
        }

        var earlyRun = await RunAsync(company, project, plan, 1, cancellationToken);
        var lateRun = await RunAsync(company, project, plan, 2, cancellationToken);
        var passed = await probe.StatusIdAsync(company, project, "PASSED", cancellationToken);
        var failed = await probe.StatusIdAsync(company, project, "FAILED", cancellationToken);
        var blocked = await probe.StatusIdAsync(company, project, "BLOCKED", cancellationToken);
        var world = new RollupWorld(
            company, project, user, plan, taggedSuite, filedSuite, earlyRun, lateRun, recovered, tagged, filed, planned, passed, failed);

        await ExecutionAsync(world, earlyRun, recovered, failed, Early, cancellationToken);
        await ExecutionAsync(world, lateRun, recovered, passed, Late, cancellationToken);
        await ExecutionAsync(world, earlyRun, tagged, passed, Early, cancellationToken);
        await ExecutionAsync(world, earlyRun, filed, blocked, Early, cancellationToken);
        await ExecutionAsync(world, earlyRun, planned, null, null, cancellationToken);

        return world;
    }

    /// <summary>A run of the plan under way, keyed <c>TR-<paramref name="number"/></c>.</summary>
    public async Task<Guid> RunAsync(Guid companyId, Guid projectId, Guid planId, int number, CancellationToken cancellationToken)
    {
        var run = await seed.RunAsync(companyId, projectId, new RunRow($"TR-{number}", number, planId), cancellationToken);
        await seed.RunStartedAsync(companyId, run, null, cancellationToken);
        return run;
    }

    public async Task ExecutionAsync(
        RollupWorld world, Guid runId, Guid caseId, Guid? statusId, DateTimeOffset? executedAt, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(world);
        var execution = await seed.ExecutionAsync(world.Company, world.Project, runId, caseId, cancellationToken);
        await seed.ExecutionVerdictAsync(world.Company, execution, statusId, executedAt, cancellationToken);
    }

    private async Task<Guid> CaseAsync(Guid companyId, Guid projectId, Guid? suiteId, int number, CancellationToken cancellationToken)
    {
        var id = await seed.CaseAsync(
            companyId, projectId, new CaseRow($"TC-{number}", number, $"Case TC-{number}") { SuiteId = suiteId }, cancellationToken);
        await seed.CaseVersionAsync(companyId, id, new VersionRow(1, null, null, false, Early), cancellationToken);
        return id;
    }
}

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The runs and executions the execution tests stand on, written past the API as the Java fixture wrote them, so a test
/// reaches only the operation it is about. <c>Plan</c> is <c>TP-1</c>, APPROVED, scoped to the Payments suite (which claims
/// case A by tag), case B and case A again — two distinct cases in three lines. <c>Run</c> holds <c>ExecA</c> (no verdict)
/// and <c>ExecB</c> (passed); <c>OldRun</c> is the release before; <c>FreshRun</c> has never started; <c>GherkinRun</c> has
/// no plan and no execution of its own yet; <c>MobileRun</c> is the sibling project's and <c>UmbraRun</c> the other client's.
/// </summary>
public sealed record ExecutionSheet(
    Guid Plan,
    Guid MobilePlan,
    Guid Run,
    Guid OldRun,
    Guid MobileRun,
    Guid FreshRun,
    Guid GherkinRun,
    Guid UmbraRun,
    Guid ExecA,
    Guid ExecB,
    Guid ExecOld,
    Guid FreshExec,
    Guid Passed,
    Guid Failed);

public sealed class ExecutionSeeder(Seed seed, RunProbe probe)
{
    private const string EntryCriteria = """[{"metric":"cases_approved","op":">=","value":100,"label":"All cases approved"}]""";

    private const string ExitCriteria = """[{"metric":"pass_rate","op":">=","value":95,"label":"95% of executed cases pass"}]""";

    public async Task<ExecutionSheet> SheetAsync(RunWorld world, RunCases cases, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(cases);
        var acme = world.People.Acme;
        var banking = world.People.Banking;
        var mobileProject = world.People.Mobile;
        var umbraCompany = world.People.Umbra;

        var plan = await seed.PlanAsync(acme, banking, new PlanRow("TP-1", 1, "Release 4.3"), cancellationToken);
        var mobilePlan = await seed.PlanAsync(acme, mobileProject, new PlanRow("TP-2", 2, "Mobile 1.0"), cancellationToken);
        await seed.PlanStatusAsync(acme, plan, "APPROVED", cancellationToken);
        await seed.PlanCriteriaAsync(acme, plan, EntryCriteria, ExitCriteria, cancellationToken);
        await seed.PlanScopeItemAsync(acme, plan, new PlanScopeRow(SuiteId: world.Suites.Payments), cancellationToken);
        await seed.PlanScopeItemAsync(acme, plan, new PlanScopeRow(CaseId: cases.CaseB), cancellationToken);
        await seed.PlanScopeItemAsync(acme, plan, new PlanScopeRow(CaseId: cases.CaseA), cancellationToken);

        var run = await seed.RunAsync(acme, banking, new RunRow("TR-1", 1, plan), cancellationToken);
        var oldRun = await seed.RunAsync(acme, banking, new RunRow("TR-2", 2, plan), cancellationToken);
        var mobileRun = await seed.RunAsync(acme, mobileProject, new RunRow("TR-3", 3, mobilePlan), cancellationToken);
        var freshRun = await seed.RunAsync(acme, banking, new RunRow("TR-4", 4, plan), cancellationToken);
        var gherkinRun = await seed.RunAsync(acme, banking, new RunRow("TR-5", 5), cancellationToken);
        await seed.RunStartedAsync(acme, run, "4.3.0", cancellationToken);
        await seed.RunStartedAsync(acme, oldRun, "4.2.0", cancellationToken);
        await seed.RunStartedAsync(acme, mobileRun, null, cancellationToken);
        await seed.RunPendingAsync(acme, freshRun, "4.4.0", cancellationToken);
        await seed.RunStartedAsync(acme, gherkinRun, "4.4.0", cancellationToken);

        var passed = await probe.StatusIdAsync(acme, banking, "PASSED", cancellationToken);
        var failed = await probe.StatusIdAsync(acme, banking, "FAILED", cancellationToken);
        // B before A, so a checklist read in insertion or id order is not the order by case key.
        var execB = await ExecutionAsync(acme, banking, run, cases.CaseB, passed, cancellationToken);
        var execA = await ExecutionAsync(acme, banking, run, cases.CaseA, null, cancellationToken);
        var execOld = await ExecutionAsync(acme, banking, oldRun, cases.CaseA, null, cancellationToken);
        await ExecutionAsync(acme, mobileProject, mobileRun, cases.MobileCase, null, cancellationToken);
        var freshExec = await ExecutionAsync(acme, banking, freshRun, cases.CaseA, null, cancellationToken);

        var umbraRun = await seed.RunAsync(umbraCompany, world.People.UmbraBanking, new RunRow("TR-1", 1), cancellationToken);
        await seed.RunStartedAsync(umbraCompany, umbraRun, null, cancellationToken);
        await ExecutionAsync(umbraCompany, world.People.UmbraBanking, umbraRun, cases.UmbraCase, null, cancellationToken);

        return new ExecutionSheet(
            plan, mobilePlan, run, oldRun, mobileRun, freshRun, gherkinRun, umbraRun, execA, execB, execOld, freshExec, passed, failed);
    }

    /// <summary>An execution of the case's newest version on release 4.3.0, with a verdict when <paramref name="statusId"/> is given.</summary>
    public async Task<Guid> ExecutionAsync(
        Guid companyId, Guid projectId, Guid runId, Guid caseId, Guid? statusId, CancellationToken cancellationToken)
    {
        var execution = await seed.ExecutionAsync(companyId, projectId, runId, caseId, cancellationToken);
        await seed.ExecutionResultAsync(companyId, execution, statusId, cancellationToken);
        return execution;
    }
}

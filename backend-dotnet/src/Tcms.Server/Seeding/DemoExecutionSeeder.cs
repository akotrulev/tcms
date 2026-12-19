using Tcms.Execution;
using Tcms.Execution.Runs;
using Tcms.Reporting;
using Tcms.Repository.Health;

namespace Tcms.Server.Seeding;

/// <summary>
/// One filled project's plan, runs and results (the Java <c>DemoExecutionSeeder</c>): a finished run and, on the full project,
/// one half worked, one not started, a CI-ingested one and a schedule.
/// </summary>
/// <remarks>
/// The read models the dashboard and the reports are drawn from are refreshed here: a command line run starts no hosted
/// worker, so the results' outbox events wait for the running server, whose handlers recompute the same figures again.
/// </remarks>
public sealed class DemoExecutionSeeder(
    IDemoStore store,
    IConfigurationService configurations,
    DemoPlanSeeder plans,
    DemoRunSeeder runs,
    IRunStatusService runStatus,
    DemoAutomationSeeder automation,
    IRollupRefresh rollups,
    IExecutionFactRefresh facts,
    ICaseHealthRecompute caseHealth)
{
    public async Task SeedAsync(
        DemoCast cast,
        DemoSeedPlan.ProjectSpec spec,
        Guid projectId,
        DemoRepository repository,
        DemoSeedReport report,
        string label,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(spec);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(report);
        if (repository.Cases.Count == 0)
        {
            return;
        }

        var full = spec.Depth == DemoSeedPlan.Depth.Full;
        var statusIds = await store.ResultStatusIdsAsync(projectId, cancellationToken);
        store.Forget();
        var configured = await configurations.ListAsync(cast.AdminId, projectId, cancellationToken);
        if (configured?.FirstOrDefault(configuration => configuration.IsDefault) is not { Id: var configurationId })
        {
            report.Note($"{spec.Key} has no default configuration, so no run was seeded.");
            return;
        }

        var release = ReleaseOf(spec.Key);
        Guid[] caseIds = [.. repository.Cases.Select(view => view.Id)];
        var planId = await plans.SeedAsync(cast, spec, projectId, release, repository.SuiteIds, report, cancellationToken);

        Task<Guid?> RunAsync(string name, string build) => runs.CreateAsync(
            cast, projectId, planId, configurationId, caseIds, name, release, build, report, cancellationToken);

        if (await RunAsync($"Regression — {release} release candidate", "1841") is { } completed)
        {
            var recorded = await runs.RecordVerdictsAsync(
                cast, projectId, completed, statusIds, full, true, report, cancellationToken);
            store.Forget();
            await runStatus.SetStatusAsync(cast.Lead, projectId, completed, new RunStatusBody("COMPLETED"), cancellationToken);
            report.Line(label, $"{spec.Key} — run closed with {recorded} results");
        }

        if (full)
        {
            if (await RunAsync("Smoke — nightly", "1842") is { } inProgress)
            {
                await runs.RecordVerdictsAsync(cast, projectId, inProgress, statusIds, true, false, report, cancellationToken);
                report.Line(label, $"{spec.Key} — one run in progress");
            }

            // No results at all, so the empty execution state is reachable without deleting anything.
            await RunAsync("Accessibility sweep — not started", "1843");

            await automation.IngestAsync(cast, projectId, configurationId, repository.Cases, report, label, cancellationToken);
            await automation.ScheduleAsync(cast, projectId, configurationId, repository.SuiteIds, report, label, cancellationToken);
        }

        store.Forget();
        await rollups.RefreshAsync(cancellationToken);
        await facts.RefreshAsync(cancellationToken);
        await caseHealth.RecomputeAsync(cancellationToken);
    }

    private static string ReleaseOf(string projectKey) => projectKey switch
    {
        "WEB" => "2026.8.0",
        "MOB" => "5.2.0",
        _ => "3.1.4",
    };
}

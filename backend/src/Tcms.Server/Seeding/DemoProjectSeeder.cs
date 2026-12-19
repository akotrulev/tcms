namespace Tcms.Server.Seeding;

/// <summary>
/// Fills one project (the Java <c>DemoProjectSeeder.seed</c>): the repository, its lifecycle, then runs and the workspace,
/// each of which needs what the one before it made.
/// </summary>
/// <remarks>
/// The caller's scope is entered in the company, and every write goes through a module service. A service here expects one
/// request's tracked rows, so each seeder forgets them before a call.
/// </remarks>
public sealed partial class DemoProjectSeeder(
    IDemoStore store,
    DemoRepositorySeeder repositorySeeder,
    DemoLifecycleSeeder lifecycle,
    DemoExecutionSeeder execution,
    DemoWorkspaceSeeder workspace,
    ILogger<DemoProjectSeeder> logger) : IDemoProjectSeeder
{
    public async Task SeedAsync(
        DemoCast cast,
        DemoSeedPlan.ProjectSpec spec,
        Guid projectId,
        bool force,
        DemoSeedReport report,
        string label,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(spec);
        ArgumentNullException.ThrowIfNull(report);
        if (spec.Depth == DemoSeedPlan.Depth.Empty)
        {
            report.Line(label, $"{spec.Key} left empty, so the empty states are reachable");
            return;
        }

        if (!force && await store.HasLiveCasesAsync(projectId, cancellationToken))
        {
            report.Note($"{spec.Key} already holds cases and was left alone. --force adds more.");
            return;
        }

        LogSeeding(projectId);
        var repository = await repositorySeeder.SeedAsync(cast, spec, projectId, cancellationToken);
        report.Line(label, $"{spec.Key} — {repository.SuiteIds.Count} suites, {repository.Cases.Count} cases");

        await lifecycle.SeedAsync(cast, spec, projectId, repository, report, label, cancellationToken);
        await execution.SeedAsync(cast, spec, projectId, repository, report, label, cancellationToken);
        store.Forget();
        await workspace.SeedAsync(cast, spec, projectId, report, label, cancellationToken);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Seeding the content of demo project {ProjectId}")]
    private partial void LogSeeding(Guid projectId);
}

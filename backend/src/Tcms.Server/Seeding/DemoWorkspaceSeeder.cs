namespace Tcms.Server.Seeding;

/// <summary>
/// Everything a project has that is not its tests or its runs (the Java <c>DemoWorkspaceSeeder</c>): documentation, the board,
/// staffing, billing and, for the full project, artifacts, a report, notification channels and API tokens.
/// </summary>
/// <remarks>The caller's scope is entered in the company. <see cref="IDemoProjectSeeder"/> calls this once per filled project.</remarks>
public sealed class DemoWorkspaceSeeder(
    DemoDocumentSeeder documents,
    DemoBoardSeeder board,
    DemoStaffingSeeder staffing,
    DemoBillingSeeder billing,
    DemoIntegrationSeeder integrations)
{
    /// <summary>Staffing and billing are seeded for a partial project too: the thin company's one project is partial.</summary>
    public async Task SeedAsync(
        DemoCast cast,
        DemoSeedPlan.ProjectSpec spec,
        Guid projectId,
        DemoSeedReport report,
        string label,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(spec);
        var full = spec.Depth == DemoSeedPlan.Depth.Full;

        await documents.DocumentationAsync(cast, projectId, full, report, label, cancellationToken);
        var issueKeys = await board.IssuesAsync(cast, projectId, full, report, label, cancellationToken);

        await staffing.SeedAsync(cast, projectId, report, label, cancellationToken);
        await billing.SeedAsync(cast, projectId, issueKeys, report, label, cancellationToken);

        if (!full)
        {
            return;
        }

        await documents.ArtifactsAsync(cast, projectId, report, label, cancellationToken);
        await documents.ReportsAsync(cast, projectId, report, label, cancellationToken);
        await integrations.ChannelsAsync(cast, projectId, report, label, cancellationToken);
        await integrations.TokensAsync(cast, projectId, report, label, cancellationToken);
    }
}

namespace Tcms.IntegrationTests.Harness;

/// <summary>The rows the permission query budgets add to a project so that every read they count has something to answer.</summary>
public sealed partial class Seed
{
    /// <summary>
    /// A project keyed <paramref name="key"/> with its defaults, one live case, and one story proposing a new area — the case
    /// is what the case search finds, the story what Home lists.
    /// </summary>
    public async Task<Guid> ProjectWithWorkAsync(Guid companyId, string key, CancellationToken cancellationToken)
    {
        var projectId = await TrackerProjectAsync(companyId, key, $"{key} product", cancellationToken);
        await CasesAsync(companyId, projectId, key, 1, 0, cancellationToken);
        await StoryRowAsync(companyId, projectId, $"{key}-1", "Seeded story", cancellationToken);
        await InCompanyAsync(
            companyId,
            "UPDATE issue SET proposed_area = 'Checkout' WHERE project_id = @project",
            cancellationToken,
            ("project", projectId));
        return projectId;
    }
}

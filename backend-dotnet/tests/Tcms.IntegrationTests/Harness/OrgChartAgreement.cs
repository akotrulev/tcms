namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The Java <c>OrgChartEndpointTest.Agreement</c> sweeps over the wire: the display path (<c>GET /org-chart</c>)
/// against the authorization path, asked as <c>GET /me/permissions?projectId=</c> with each person's own session
/// ("can open" = holds <c>project:read</c> there, which is what the Java's <c>ProjectAccess.canView</c> evaluates).
/// Each sweep returns its disagreements as sentences, so an empty list is the passing answer and a failure names them.
/// </summary>
/// <param name="api">The test's client.</param>
/// <param name="sessions">A session for every person the sweeps may ask about, by user id.</param>
public sealed class OrgChartAgreement(ApiClient api, IReadOnlyDictionary<Guid, string> sessions)
{
    private const string ProjectRead = "project:read";

    /// <summary>Whether <paramref name="userId"/> holds <c>project:read</c> on <paramref name="projectId"/>.</summary>
    public async Task<bool> CanOpenAsync(Guid userId, Guid projectId, CancellationToken cancellationToken)
    {
        var held = await api.Me(sessions[userId]).PermissionKeysAsync(projectId, cancellationToken);
        return held.Contains(ProjectRead);
    }

    /// <summary>Every column served to one of <paramref name="readers"/> for a project that reader cannot open.</summary>
    public async Task<IReadOnlyList<string>> ColumnsTheReaderCannotOpenAsync(
        IEnumerable<Guid> readers, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(readers);
        var leaked = new List<string>();
        foreach (var reader in readers)
        {
            var view = await api.OrgChart(sessions[reader]).GetAsync(cancellationToken);
            foreach (var column in view.Chart.Projects)
            {
                if (!await CanOpenAsync(reader, column.Id, cancellationToken))
                {
                    leaked.Add($"{reader} was served a column for {column.Id} ({column.Name}) and cannot open it");
                }
            }
        }

        return leaked;
    }

    /// <summary>Every cell, on any of <paramref name="readers"/>' charts, for a project its own person cannot open.</summary>
    public async Task<IReadOnlyList<string>> CellsTheirPersonCannotOpenAsync(
        IEnumerable<Guid> readers, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(readers);
        var disagreements = new List<string>();
        foreach (var reader in readers)
        {
            var view = await api.OrgChart(sessions[reader]).GetAsync(cancellationToken);
            foreach (var person in view.Chart.People)
            {
                foreach (var cell in person.Projects)
                {
                    if (!await CanOpenAsync(person.Id, cell.ProjectId, cancellationToken))
                    {
                        disagreements.Add($"read by {reader}: {person.Id} has a cell on {cell.ProjectId} and cannot open it");
                    }
                }
            }
        }

        return disagreements;
    }

    /// <summary>
    /// On <paramref name="view"/>, every (person, column) of <paramref name="columns"/> the person can open and has no
    /// cell for, a person holding a company role excepted: a Company Admin reaches every project through a COMPANY-scope
    /// grant and correctly has no cell.
    /// </summary>
    public async Task<IReadOnlyList<string>> ViewableProjectsWithoutACellAsync(
        OrgChartView view, IReadOnlyList<Guid> columns, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(columns);
        var missing = new List<string>();
        foreach (var person in view.Chart.People.Where(person => person.CompanyRoles.Count == 0))
        {
            foreach (var projectId in columns)
            {
                var hasCell = person.Projects.Any(cell => cell.ProjectId == projectId);
                if (!hasCell && await CanOpenAsync(person.Id, projectId, cancellationToken))
                {
                    missing.Add($"{person.Id} can open {projectId} and has no cell");
                }
            }
        }

        return missing;
    }
}

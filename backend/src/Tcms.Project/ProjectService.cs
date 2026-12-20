using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using ProjectEntity = Tcms.Project.Persistence.Project;
using ProjectView = Tcms.Http.Contract.Project;

namespace Tcms.Project;

/// <summary>
/// Which projects a caller may see, and what they are told about them — the Java <c>ProjectService</c>'s reads and its one
/// assembler. Visibility is <see cref="ProjectGate"/>'s; this class only renders what passed it, so a write's response and
/// the <c>GET</c> after it cannot differ.
/// </summary>
/// <remarks>
/// Visibility is resolved per project through the evaluator rather than by one joined query: a second answer to "may they?"
/// beside the evaluator is the bug class plan §6b names. The case counts and role names are one grouped query each.
/// </remarks>
internal sealed class ProjectService(
    TcmsDbContext db, ProjectGate gate, IProjectAccess access, IClientDirectory clients, ICompanyContext companyContext)
    : IProjectViews
{
    /// <summary>Every visible project, archived ones included and marked, by name. Empty is the ordinary answer for a member with no grant.</summary>
    public async Task<IReadOnlyList<ProjectView>> ListVisibleAsync(Guid userId, CancellationToken cancellationToken) =>
        await ViewsAsync(await gate.AllVisibleAsync(userId, cancellationToken), userId, true, cancellationToken);

    /// <summary>One project, or null when the caller may not see it — for any of the three reasons alike.</summary>
    public async Task<ProjectView?> FindVisibleAsync(Guid userId, Guid projectId, CancellationToken cancellationToken) =>
        await gate.VisibleAsync(userId, projectId, cancellationToken) is { } project
            ? (await ViewsAsync([project], userId, true, cancellationToken))[0]
            : null;

    /// <summary>
    /// A project created in this transaction: no count query, because it provably has no cases. <c>myRole</c> is still read —
    /// a creator is granted nothing on the project, so a company-wide Member reaches it by inheritance (§34).
    /// </summary>
    public async Task<ProjectView> ViewOfCreatedAsync(ProjectEntity project, Guid userId, CancellationToken cancellationToken) =>
        (await ViewsAsync([project], userId, false, cancellationToken))[0];

    /// <summary>A project a write has just changed, counted: an archived project usually has a great many cases.</summary>
    public async Task<ProjectView> ViewOfChangedAsync(ProjectEntity project, Guid userId, CancellationToken cancellationToken) =>
        (await ViewsAsync([project], userId, true, cancellationToken))[0];

    private async Task<IReadOnlyList<ProjectView>> ViewsAsync(
        IReadOnlyList<ProjectEntity> projects, Guid userId, bool countCases, CancellationToken cancellationToken)
    {
        if (projects.Count == 0)
        {
            return [];
        }

        Guid[] ids = [.. projects.Select(project => project.Id)];
        var counts = countCases ? await CaseCountsAsync(ids, cancellationToken) : new Dictionary<Guid, long>();
        var roles = await access.EffectiveProjectRoleNamesAsync(userId, ids, cancellationToken);
        var clientNames = await ClientNamesAsync(projects, cancellationToken);
        return projects.Select(project => new ProjectView(
                archived: project.IsArchived,
                caseCount: checked((int)counts.GetValueOrDefault(project.Id)),
                client: project.ClientId is { } clientId && clientNames.TryGetValue(clientId, out var name)
                    ? new ClientRef(clientId, name)
                    : null,
                color: ContractEnum.Parse<ProjectColor>(project.Color),
                description: project.Description,
                id: project.Id,
                key: project.Key,
                myRole: roles.GetValueOrDefault(project.Id),
                name: project.Name))
            .ToList();
    }

    /// <summary>
    /// Live cases per project — the Java <c>countLiveCasesByProject</c>: not soft-deleted, and not under a soft-deleted suite.
    /// A project with no case has no row, which reads as zero.
    /// </summary>
    private async Task<Dictionary<Guid, long>> CaseCountsAsync(Guid[] projectIds, CancellationToken cancellationToken)
    {
        var companyId = companyContext.CompanyId ?? throw new CompanyContextMissingException();
        var rows = await db.Database.SqlQuery<ProjectCaseCount>($"""
            SELECT tc.project_id AS "ProjectId", COUNT(*) AS "CaseCount"
              FROM test_case tc
              LEFT JOIN suite s ON s.id = tc.suite_id
             WHERE tc.company_id = {companyId}
               AND tc.project_id = ANY({projectIds})
               AND tc.deleted_at IS NULL
               AND (tc.suite_id IS NULL OR s.deleted_at IS NULL)
             GROUP BY tc.project_id
            """).ToListAsync(cancellationToken);
        return rows.ToDictionary(row => row.ProjectId, row => row.CaseCount);
    }

    /// <summary>
    /// The names of the clients the projects point at, in one lookup — and none at all for a company whose projects name no
    /// client, the common path. A client the caller cannot see is absent, which renders as no client.
    /// </summary>
    private async Task<IReadOnlyDictionary<Guid, string>> ClientNamesAsync(
        IReadOnlyList<ProjectEntity> projects, CancellationToken cancellationToken)
    {
        Guid[] clientIds = [.. projects.Select(project => project.ClientId).OfType<Guid>().Distinct()];
        return clientIds.Length == 0
            ? new Dictionary<Guid, string>()
            : await clients.NamesOfAsync(clientIds, cancellationToken);
    }
}

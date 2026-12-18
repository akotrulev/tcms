using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Tenancy.Persistence;
using CaseStatusRow = Tcms.Project.Persistence.CaseStatus;
using CaseStatusView = Tcms.Http.Contract.CaseStatus;

namespace Tcms.Execution;

/// <summary>A project's result statuses by id — the Java <c>ResultStatuses</c>, over <c>project</c>'s table.</summary>
internal sealed class ResultStatuses(TcmsDbContext db)
{
    public async Task<IReadOnlyDictionary<Guid, CaseStatusView>> ByIdAsync(Guid projectId, CancellationToken cancellationToken) =>
        (await InOrderAsync(projectId, cancellationToken)).ToDictionary(status => status.Id);

    /// <summary>In the project's own order, position then name: the first of a kind is the one the project prefers.</summary>
    public async Task<IReadOnlyList<CaseStatusView>> InOrderAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var rows = await db.Set<CaseStatusRow>().AsNoTracking()
            .Where(status => status.ProjectId == projectId)
            .OrderBy(status => status.Position)
            .ThenBy(status => status.Name)
            .ToListAsync(cancellationToken);
        return [.. rows.Select(ViewOf)];
    }

    /// <summary>
    /// The contract requires a colour while the column is nullable. The project seed sets every one and nothing else writes a
    /// status, so a null is a data defect and fails loudly, as <c>project</c>'s own status list does.
    /// </summary>
    private static CaseStatusView ViewOf(CaseStatusRow status) =>
        new(
            status.Color ?? throw new InvalidOperationException($"Status {status.Id} has no colour."),
            status.CountsAsPass,
            status.Id,
            status.IsFinal,
            ContractEnum.Parse<StatusKind>(status.Kind),
            status.Name);
}

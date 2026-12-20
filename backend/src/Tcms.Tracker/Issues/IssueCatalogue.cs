using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Tenancy.Persistence;
using IssueStatusRow = Tcms.Tracker.Persistence.IssueStatus;
using IssueTypeEntity = Tcms.Tracker.Persistence.IssueType;

namespace Tcms.Tracker.Issues;

/// <summary>The issue types and statuses of one or more projects, by id: what every issue row points into.</summary>
internal sealed record IssueCatalogue(
    IReadOnlyDictionary<Guid, IssueTypeEntity> Types, IReadOnlyDictionary<Guid, IssueStatusRow> Statuses)
{
    public static async Task<IssueCatalogue> LoadAsync(
        TcmsDbContext db, IReadOnlyCollection<Guid> projectIds, CancellationToken cancellationToken)
    {
        var types = await db.Set<IssueTypeEntity>().AsNoTracking()
            .Where(type => projectIds.Contains(type.ProjectId))
            .ToDictionaryAsync(type => type.Id, cancellationToken);
        var statuses = await db.Set<IssueStatusRow>().AsNoTracking()
            .Where(status => projectIds.Contains(status.ProjectId))
            .ToDictionaryAsync(status => status.Id, cancellationToken);
        return new IssueCatalogue(types, statuses);
    }

    /// <summary>The project's first status by position, which a new issue enters. Never looked up by name.</summary>
    public IssueStatusRow? Opening() => Statuses.Values.OrderBy(status => status.Position).ThenBy(status => status.Id).FirstOrDefault();

    public IssueTypeRow? TypeRow(Guid? typeId) =>
        typeId is { } id && Types.TryGetValue(id, out var type)
            ? new IssueTypeRow(type.Id, type.Name, LevelOf(type), type.CountsTowardCompletion)
            : null;

    public static IssueLevel LevelOf(IssueTypeEntity type) => ContractEnum.Parse<IssueLevel>(type.Level);

    public static IssueStatusKind KindOf(IssueStatusRow status) => ContractEnum.Parse<IssueStatusKind>(status.Kind);

    public static IssueTypeRef Ref(IssueTypeEntity type) =>
        new(type.CountsTowardCompletion, type.Id, LevelOf(type), type.Name);

    public static IssueStatusRef Ref(IssueStatusRow status) =>
        new(status.Id, KindOf(status), status.Name, status.Position, ContractEnum.ParseOrNull<IssueStatusRole>(status.Role));
}

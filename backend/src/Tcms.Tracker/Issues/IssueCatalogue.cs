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

    /// <summary>
    /// The status a new issue of this type enters when the caller names none: the first by position for a type that needs
    /// refinement, else the one holding the <c>TO_DO</c> role. Found by role and position, never by name.
    /// </summary>
    public IssueStatusRow? Start(Guid typeId) =>
        Types.TryGetValue(typeId, out var type) && type.NeedsRefinement ? Opening() : StatusIn(IssueStatusRole.TO_DO);

    /// <summary>The project's one status that holds <paramref name="role"/>, or null.</summary>
    public IssueStatusRow? StatusIn(IssueStatusRole role) =>
        Statuses.Values.SingleOrDefault(status => RoleOf(status) == role);

    public IssueTypeRow? TypeRow(Guid? typeId) =>
        typeId is { } id && Types.TryGetValue(id, out var type)
            ? new IssueTypeRow(type.Id, type.Name, LevelOf(type), type.CountsTowardCompletion)
            : null;

    public static IssueLevel LevelOf(IssueTypeEntity type) => ContractEnum.Parse<IssueLevel>(type.Level);

    public static IssueStatusRole? RoleOf(IssueStatusRow status) => ContractEnum.ParseOrNull<IssueStatusRole>(status.Role);

    public static IssueStatusKind KindOf(IssueStatusRow status) => ContractEnum.Parse<IssueStatusKind>(status.Kind);

    public static IssueTypeRef Ref(IssueTypeEntity type) =>
        new(type.CountsTowardCompletion, type.Id, LevelOf(type), type.Name);

    public static IssueStatusRef Ref(IssueStatusRow status) =>
        new(status.Id, KindOf(status), status.Name, status.Position, RoleOf(status));
}

using Tcms.Http.Contract;

namespace Tcms.Project;

/// <summary>Teams by id, inside one company — the Java <c>TeamDirectory</c>, implemented by <c>Tcms.Identity</c>.</summary>
public interface ITeamDirectory
{
    /// <summary>Each of <paramref name="teamIds"/> that is a team of <paramref name="companyId"/>; any other id is absent.</summary>
    Task<IReadOnlyDictionary<Guid, TeamRef>> ResolveAsync(
        Guid companyId, IReadOnlyCollection<Guid> teamIds, CancellationToken cancellationToken);

    /// <summary>Team <paramref name="teamId"/> of <paramref name="companyId"/>, or null — for no id, an unknown id, or another company's team.</summary>
    Task<TeamRef?> FindAsync(Guid companyId, Guid? teamId, CancellationToken cancellationToken);
}

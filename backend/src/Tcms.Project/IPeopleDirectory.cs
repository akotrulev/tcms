using Tcms.Http.Contract;

namespace Tcms.Project;

/// <summary>
/// People as a company renders them — the Java <c>PeopleDirectory</c>, implemented by <c>Tcms.Identity</c>. The name is
/// the membership's display name (§6u), falling back to the account's canonical name.
/// </summary>
public interface IPeopleDirectory
{
    /// <summary>Each of <paramref name="userIds"/> that has an account, keyed by id; an unknown id is absent.</summary>
    Task<IReadOnlyDictionary<Guid, UserRef>> ResolveAsync(
        Guid companyId, IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken);

    /// <summary>Every non-REMOVED member of <paramref name="companyId"/>, by display name without case.</summary>
    Task<IReadOnlyList<UserRef>> MembersOfAsync(Guid companyId, CancellationToken cancellationToken);
}

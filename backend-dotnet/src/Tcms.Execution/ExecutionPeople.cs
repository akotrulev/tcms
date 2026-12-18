using Tcms.Http.Contract;
using Tcms.Identity;
using Tcms.Project;

namespace Tcms.Execution;

/// <summary>
/// The people of this module's rows — the Java <c>ExecutionPeople</c>. A name is what the company membership calls somebody,
/// which is <see cref="IPeopleDirectory"/>'s rule.
/// </summary>
internal sealed class ExecutionPeople(ICompanyMembershipRepository memberships, IPeopleDirectory people)
{
    /// <summary>
    /// Whether <paramref name="userId"/> may be handed work in this company. Asked of the membership, not of the directory:
    /// accounts are instance-wide, so a lookup by id would accept another client's user.
    /// </summary>
    public Task<bool> IsActiveMemberAsync(Guid companyId, Guid userId, CancellationToken cancellationToken) =>
        memberships.IsActiveMemberAsync(companyId, userId, cancellationToken);

    public async Task<PeopleIndex> ResolveAsync(
        Guid companyId, IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken) =>
        new(await people.ResolveAsync(companyId, userIds, cancellationToken));

    /// <summary>A row's person, null for no id (unassigned, unexecuted) and for one that no longer resolves.</summary>
    internal sealed class PeopleIndex(IReadOnlyDictionary<Guid, UserRef> resolved)
    {
        public UserRef? this[Guid? userId] => userId is { } id ? resolved.GetValueOrDefault(id) : null;
    }
}

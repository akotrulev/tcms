using Tcms.Http.Contract;
using Tcms.Project;

namespace Tcms.Repository.Cases;

/// <summary>
/// People by id for the owner, author, uploader and decider a case view names — the Java <c>CaseOwners</c>. The answer
/// tolerates a null key: a case with no owner looks itself up by <c>null</c>, and a map whose null-key behaviour depended on
/// whether the page happened to name anybody would be a 500 that appears only on data nobody fixtures.
/// </summary>
internal sealed class CaseOwners(IPeopleDirectory people)
{
    public async Task<PeopleIndex> ResolveAsync(Guid companyId, IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken) =>
        new(await people.ResolveAsync(companyId, userIds, cancellationToken));

    public sealed class PeopleIndex(IReadOnlyDictionary<Guid, UserRef> resolved)
    {
        public UserRef? this[Guid? userId] => userId is { } id ? resolved.GetValueOrDefault(id) : null;
    }
}

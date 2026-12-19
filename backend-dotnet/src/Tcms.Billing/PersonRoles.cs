using Tcms.Identity;
using Tcms.Tenancy;

namespace Tcms.Billing;

/// <summary>
/// The middle rung of the rate ladder: which roles a person is staffed with on a project. A pricing question, never "may they".
/// Read through <c>identity</c>'s own projections, so that no second query computes who holds what.
/// </summary>
internal sealed class PersonRoles(IRoleAssignmentRepository assignments, RoleNames roles, ICompanyContext companyContext)
{
    public async Task<HeldRoles> HeldByAsync(IReadOnlyCollection<Guid> personIds, CancellationToken cancellationToken)
    {
        if (personIds.Count == 0)
        {
            return Of([], new Dictionary<string, Guid>(StringComparer.Ordinal));
        }

        var companyId = companyContext.CompanyId ?? throw new CompanyContextMissingException();
        var idByName = (await roles.ByIdAsync(cancellationToken))
            .ToDictionary(role => role.Value, role => role.Key, StringComparer.Ordinal);
        return Of(await assignments.ProjectRolesHeldByAsync(companyId, personIds, cancellationToken), idByName);
    }

    /// <summary>Grants as role ids, split by whether they name a project; a name outside the catalogue is dropped.</summary>
    internal static HeldRoles Of(IEnumerable<HeldProjectRole> grants, IReadOnlyDictionary<string, Guid> idByName)
    {
        var known = grants.Where(grant => idByName.ContainsKey(grant.RoleName)).ToList();
        return new HeldRoles(
            known.Where(grant => grant.ProjectId is not null)
                .GroupBy(grant => (grant.UserId, grant.ProjectId!.Value))
                .ToDictionary(group => group.Key, group => Ids(group, idByName)),
            known.Where(grant => grant.ProjectId is null)
                .GroupBy(grant => grant.UserId)
                .ToDictionary(group => group.Key, group => Ids(group, idByName)));
    }

    private static IReadOnlySet<Guid> Ids(IEnumerable<HeldProjectRole> grants, IReadOnlyDictionary<string, Guid> idByName) =>
        grants.Select(grant => idByName[grant.RoleName]).ToHashSet();
}

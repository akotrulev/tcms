using Tcms.Http;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// One member per built-in role, each granted that role the way the product would: a PROJECT-scope role on a
/// project, a COMPANY-scope role company-wide, the Company Member baseline by the baseline itself, and a SYSTEM role
/// not at all (it is not a membership question). Coercing a role to another scope would test an arrangement the
/// grant service refuses.
/// </summary>
public sealed class RolePersonaSeeder(Seed seed, IIdGenerator ids)
{
    public async Task<IReadOnlyList<RolePersona>> SeedAsync(
        Guid companyId, Guid projectId, IReadOnlyList<RoleRow> roles, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(roles);
        var personas = new List<RolePersona>();
        foreach (var role in roles)
        {
            var userId = await seed.AccountAsync($"role-{role.ShortName}-{ids.NewId():N}@baseline.test", $"{role.Name} persona", null, cancellationToken);
            await seed.MembershipAsync(companyId, userId, $"{role.Name} persona", MembershipState.Active, cancellationToken);
            await seed.CompanyReadBaselineAsync(companyId, cancellationToken);
            await GrantAtItsOwnScopeAsync(companyId, projectId, role, userId, cancellationToken);
            personas.Add(new RolePersona(role, userId));
        }

        return personas;
    }

    private Task GrantAtItsOwnScopeAsync(Guid companyId, Guid projectId, RoleRow role, Guid userId, CancellationToken cancellationToken) =>
        (role.Id == RoleIds.CompanyMember, role.Scope) switch
        {
            (true, _) => Task.CompletedTask,
            (false, "PROJECT") => seed.ProjectGrantAsync(companyId, role.Id, userId, projectId, cancellationToken),
            (false, "COMPANY") => seed.CompanyGrantAsync(companyId, role.Id, userId, cancellationToken),
            _ => Task.CompletedTask,
        };
}

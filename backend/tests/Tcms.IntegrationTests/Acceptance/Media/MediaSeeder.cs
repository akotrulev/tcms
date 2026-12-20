using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Media;

/// <summary>Writes a <see cref="MediaWorld"/>, fresh for every test.</summary>
public sealed class MediaSeeder(Seed seed, Func<Guid, Guid, Task<string>> signIn, CancellationToken cancellationToken)
{
    public async Task<MediaWorld> SeedAsync()
    {
        var company = await seed.TrackerCompanyAsync(cancellationToken);
        var project = await seed.TrackerProjectAsync(company, "MED", "Media", cancellationToken);
        var other = await seed.TrackerProjectAsync(company, "OPS", "Operations", cancellationToken);
        var umbra = await seed.TrackerCompanyAsync(cancellationToken);
        var umbraProject = await seed.TrackerProjectAsync(umbra, "MED", "Umbra Media", cancellationToken);

        var manager = await seed.TrackerMemberAsync(company, "Mara Manager", RoleIds.Manager, [project], cancellationToken);
        var member = await seed.TrackerMemberAsync(company, "Milo Member", RoleIds.Member, [project, other], cancellationToken);
        var colleague = await seed.TrackerMemberAsync(company, "Cora Colleague", RoleIds.Member, [project], cancellationToken);
        var companyAdmin = await CompanyRoleAsync(company, "Ada Admin", RoleIds.CompanyAdmin);
        var finance = await CompanyRoleAsync(company, "Fin Finance", RoleIds.Finance);
        var accountManager = await CompanyRoleAsync(company, "Alex Account", RoleIds.AccountManager);
        var instanceAdmin = await seed.TrackerMemberAsync(company, "Ines Instance", cancellationToken);
        await seed.InstanceAdminAsync(instanceAdmin, cancellationToken);
        var noGrant = await seed.TrackerMemberAsync(company, "Nina Nowhere", cancellationToken);
        var outsider = await seed.TrackerMemberAsync(umbra, "Otto Outsider", RoleIds.Member, [umbraProject], cancellationToken);
        await seed.CompanyReadBaselineAsync(company, cancellationToken);
        await seed.CompanyReadBaselineAsync(umbra, cancellationToken);

        return new MediaWorld(
            company,
            project,
            other,
            umbra,
            umbraProject,
            await PersonAsync(manager, company),
            await PersonAsync(member, company),
            await PersonAsync(colleague, company),
            await PersonAsync(companyAdmin, company),
            await PersonAsync(finance, company),
            await PersonAsync(accountManager, company),
            await PersonAsync(instanceAdmin, company),
            await PersonAsync(noGrant, company),
            await PersonAsync(outsider, umbra));
    }

    private async Task<Guid> CompanyRoleAsync(Guid company, string name, Guid roleId)
    {
        var userId = await seed.TrackerMemberAsync(company, name, cancellationToken);
        await seed.CompanyGrantAsync(company, roleId, userId, cancellationToken);
        return userId;
    }

    private async Task<MediaPerson> PersonAsync(Guid userId, Guid company) => new(userId, company, await signIn(userId, company));
}

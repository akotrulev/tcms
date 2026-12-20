using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.TwoRoles;

/// <summary>A signed-in member of the company.</summary>
public sealed record Person(Guid Id, string Email, string Name, string Session);

/// <summary>
/// The people and projects of the plan 034 acceptance tests, under the names of
/// <c>docs/test-cases/034-two-project-roles.md</c>: Alpha has one Manager (Mara) and one Member (Milo), Beta has Bruno as
/// Manager, Ada is the Company Admin and Nina is on no project.
/// </summary>
public sealed record TwoRolesWorld
{
    public required Guid Company { get; init; }
    public required Guid Alpha { get; init; }
    public required Guid Beta { get; init; }
    public required Person Ada { get; init; }
    public required Person Mara { get; init; }
    public required Person Milo { get; init; }
    public required Person Bruno { get; init; }
    public required Person Nina { get; init; }
    public required Guid AdaGrant { get; init; }
    public required Guid MaraGrant { get; init; }
    public required Guid MiloGrant { get; init; }
    public required Guid BrunoGrant { get; init; }
}

/// <summary>Writes a <see cref="TwoRolesWorld"/> past the API, so no arrangement depends on an endpoint under test.</summary>
public sealed class TwoRolesSeeder(Seed seed, Func<Guid, Guid, Task<string>> sessionFor, CancellationToken cancellationToken)
{
    public async Task<TwoRolesWorld> SeedAsync()
    {
        var company = await CompanyAsync("Northwind");
        var alpha = await ProjectAsync(company, "ALPHA", "Alpha");
        var beta = await ProjectAsync(company, "BETA", "Beta");
        var ada = await PersonAsync(company, "Ada");
        var mara = await PersonAsync(company, "Mara");
        var milo = await PersonAsync(company, "Milo");
        var bruno = await PersonAsync(company, "Bruno");
        var nina = await PersonAsync(company, "Nina");
        var adaGrant = await seed.CompanyGrantAsync(company, RoleIds.CompanyAdmin, ada.Id, cancellationToken);
        var maraGrant = await seed.ProjectGrantAsync(company, RoleIds.Manager, mara.Id, alpha, cancellationToken);
        var miloGrant = await seed.ProjectGrantAsync(company, RoleIds.Member, milo.Id, alpha, cancellationToken);
        var brunoGrant = await seed.ProjectGrantAsync(company, RoleIds.Manager, bruno.Id, beta, cancellationToken);
        await seed.CompanyReadBaselineAsync(company, cancellationToken);
        return new TwoRolesWorld
        {
            Company = company,
            Alpha = alpha,
            Beta = beta,
            Ada = ada,
            Mara = mara,
            Milo = milo,
            Bruno = bruno,
            Nina = nina,
            AdaGrant = adaGrant,
            MaraGrant = maraGrant,
            MiloGrant = miloGrant,
            BrunoGrant = brunoGrant,
        };
    }

    public async Task<Guid> CompanyAsync(string name)
    {
        var company = await seed.NamedCompanyAsync(name, cancellationToken);
        await seed.CompanyDefaultsAsync(company, cancellationToken);
        return company;
    }

    public async Task<Guid> ProjectAsync(Guid company, string key, string name)
    {
        var project = await seed.NamedProjectAsync(company, key, name, cancellationToken);
        await seed.ProjectDefaultsAsync(company, project, cancellationToken);
        return project;
    }

    /// <summary>An active member of <paramref name="company"/> with no grant, signed in.</summary>
    public async Task<Person> PersonAsync(Guid company, string name)
    {
        var email = $"{name.ToLowerInvariant()}-{seed.NewId():N}@acme.test";
        var id = await seed.AccountAsync(email, name, null, cancellationToken);
        await seed.MembershipAsync(company, id, name, MembershipState.Active, cancellationToken);
        return new Person(id, email, name, await sessionFor(id, company));
    }
}

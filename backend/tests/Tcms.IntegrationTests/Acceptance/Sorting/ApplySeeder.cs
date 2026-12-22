using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Sorting;

/// <summary>Writes an <see cref="ApplyWorld"/>, fresh for every test.</summary>
public sealed class ApplySeeder(Seed seed, ApiClient api, Func<Guid, Guid, Task<string>> signIn, CancellationToken cancellationToken)
{
    public async Task<ApplyWorld> SeedAsync()
    {
        var company = await seed.TrackerCompanyAsync(cancellationToken);
        var alpha = await seed.TrackerProjectAsync(company, "ALP", "Alpha Payments", cancellationToken);
        var beta = await seed.TrackerProjectAsync(company, "BET", "Beta Mobile", cancellationToken);
        var umbra = await seed.TrackerCompanyAsync(cancellationToken);
        var umbraProject = await seed.TrackerProjectAsync(umbra, "UMB", "Umbra Secret", cancellationToken);

        var mara = await seed.TrackerMemberAsync(company, "Mara Manager", RoleIds.Manager, [alpha, beta], cancellationToken);
        var mila = await seed.TrackerMemberAsync(company, "Mila Member", RoleIds.Member, [alpha, beta], cancellationToken);
        var nina = await seed.TrackerMemberAsync(company, "Nina Nowhere", cancellationToken);
        var maraSession = await signIn(mara, company);

        var payments = await seed.FeatureValueAsync(company, alpha, null, "Payments", "payments", null, 0, false, cancellationToken);
        var checkout = await seed.FeatureValueAsync(company, alpha, null, "Checkout", "checkout", null, 1, false, cancellationToken);
        await seed.FeatureValueAsync(company, beta, null, "Mobile", "mobile", null, 0, false, cancellationToken);
        var web = await seed.StackRowAsync(company, alpha, "Web", 1, null, cancellationToken);
        var apiStack = await seed.StackRowAsync(company, alpha, "API", 2, null, cancellationToken);
        var audiences = await api.Classification(maraSession).DimensionAsync(alpha, "audience", cancellationToken);

        return new ApplyWorld(
            company,
            alpha,
            beta,
            umbra,
            umbraProject,
            new ApplyActor(mara, maraSession),
            new ApplyActor(mila, await signIn(mila, company)),
            new ApplyActor(nina, await signIn(nina, company)),
            payments,
            checkout,
            audiences.Values.Single(value => value.Name == "Internal").Id,
            audiences.Values.Single(value => value.Name == "Customer facing").Id,
            audiences.Values.Single(value => value.Name == "Operator facing").Id,
            web,
            apiStack);
    }
}

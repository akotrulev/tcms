namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The people and projects of Java's <c>AiProposalEndpointTest</c> (plan 027 Q6), in the lifecycle crew's two companies: the engineer holds <c>case:create</c>, the
/// reader holds <c>project:read</c> and no <c>project:contribute</c>, the no-grant member holds nothing and must get 404 never 403, Locked is the sibling project granted to
/// nobody, and <c>Payments</c> is the suite a legal proposal files its case into. No case, proposal or page exists until a test makes one.
/// </summary>
public sealed class AiProposalSeeder(Seed seed)
{
    public Task<CaseLifecycleWorld> SeedAsync(CancellationToken cancellationToken) =>
        new CaseLifecycleSeeder(seed).SeedAsync("AP", cancellationToken);
}

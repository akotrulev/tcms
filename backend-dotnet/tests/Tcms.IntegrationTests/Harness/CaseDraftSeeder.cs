namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The cases of Java's <c>CaseDraftEndpointTest</c>: three in Banking (<c>Checkout</c> for most tests, <c>Refund</c> for the empty
/// buffer, <c>Settlement</c> for the promotion path), one in the locked project and one in Umbra, all at lock version 0 and with no
/// draft row.
/// </summary>
public sealed record CaseDraftWorld(CaseLifecycleWorld Crew, Guid Checkout, Guid Refund, Guid Settlement, Guid LockedCase, Guid UmbraCase);

public sealed class CaseDraftSeeder(Seed seed)
{
    public async Task<CaseDraftWorld> SeedAsync(CancellationToken cancellationToken)
    {
        var crew = await new CaseLifecycleSeeder(seed).SeedAsync("DR", cancellationToken);

        var checkout = await Filed(crew.Acme, crew.Banking, crew.Payments, "TC-901", 901, "Checkout with a saved card", cancellationToken);
        var refund = await Filed(crew.Acme, crew.Banking, crew.Payments, "TC-902", 902, "Refund a settled payment", cancellationToken);
        var settlement = await Filed(crew.Acme, crew.Banking, crew.Payments, "TC-903", 903, "Settle at end of day", cancellationToken);
        var lockedCase = await Filed(crew.Acme, crew.Locked, crew.LockedSuite, "TC-904", 904, "In the locked project", cancellationToken);
        var umbraCase = await Filed(crew.Umbra, crew.UmbraBanking, crew.UmbraSuite, "TC-901", 901, "Checkout with a saved card", cancellationToken);

        return new CaseDraftWorld(crew, checkout, refund, settlement, lockedCase, umbraCase);
    }

    private Task<Guid> Filed(
        Guid company, Guid project, Guid suite, string key, long keySeq, string title, CancellationToken cancellationToken) =>
        seed.CaseAsync(company, project, new CaseRow(key, keySeq, title) { SuiteId = suite }, cancellationToken);
}

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The cases of Java's <c>CaseQuarantineEndpointTest</c>: three automated cases in Banking, none with a <c>case_flake</c> row
/// (the quarantine writes it), one in the locked project and one in Umbra.
/// </summary>
public sealed record CaseQuarantineWorld(CaseLifecycleWorld Crew, Guid Flaky, Guid Flaky2, Guid Flaky3, Guid LockedCase, Guid UmbraCase);

public sealed class CaseQuarantineSeeder(Seed seed)
{
    public async Task<CaseQuarantineWorld> SeedAsync(CancellationToken cancellationToken)
    {
        var crew = await new CaseLifecycleSeeder(seed).SeedAsync("QR", cancellationToken);

        var flaky = await Automated(crew.Acme, crew.Banking, crew.Payments, "TC-901", 901, "Checkout with a saved card", cancellationToken);
        var flaky2 = await Automated(crew.Acme, crew.Banking, crew.Payments, "TC-902", 902, "Checkout with a new card", cancellationToken);
        var flaky3 = await Automated(crew.Acme, crew.Banking, crew.Payments, "TC-903", 903, "Refund a settled payment", cancellationToken);
        var lockedCase = await Automated(crew.Acme, crew.Locked, crew.LockedSuite, "TC-904", 904, "In the locked project", cancellationToken);
        var umbraCase = await Automated(crew.Umbra, crew.UmbraBanking, crew.UmbraSuite, "TC-901", 901, "Checkout with a saved card", cancellationToken);

        return new CaseQuarantineWorld(crew, flaky, flaky2, flaky3, lockedCase, umbraCase);
    }

    private Task<Guid> Automated(
        Guid company, Guid project, Guid suite, string key, long keySeq, string title, CancellationToken cancellationToken) =>
        seed.CaseAsync(company, project, new CaseRow(key, keySeq, title) { SuiteId = suite, Automation = "AUTOMATED" }, cancellationToken);
}

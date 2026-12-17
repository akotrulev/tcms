namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The cases of Java's <c>CaseAttachmentEndpointTest</c> (plan 027 Q6), in the lifecycle crew's two companies: three cases in Banking's Payments suite
/// (<c>CaseA</c>, the one most tests act on, <c>CaseB</c> and <c>CaseC</c>, so a test that attaches need not fight one asserting an empty list and the per-owner scoping has something
/// to be wrong about), <c>LockedCase</c> in the sibling project nobody here is granted, and <c>UmbraCase</c> in the other client, keyed like Acme's. Every case is
/// automated, as the Java wrote them. The persona this class is really about is the crew's robot (Automation Service): it holds <c>result:submit</c> and not
/// <c>case:edit</c>.
/// </summary>
public sealed record CaseAttachmentWorld(
    CaseLifecycleWorld Crew,
    Guid CaseA,
    Guid CaseB,
    Guid CaseC,
    Guid LockedCase,
    Guid UmbraCase);

public sealed class CaseAttachmentSeeder(Seed seed)
{
    public async Task<CaseAttachmentWorld> SeedAsync(CancellationToken cancellationToken)
    {
        var crew = await new CaseLifecycleSeeder(seed).SeedAsync("AQ", cancellationToken);
        var caseA = await Case(crew.Acme, crew.Banking, crew.Payments, "TC-1", 901, "Checkout with a saved card", cancellationToken);
        var caseB = await Case(crew.Acme, crew.Banking, crew.Payments, "TC-2", 902, "Checkout with a new card", cancellationToken);
        var caseC = await Case(crew.Acme, crew.Banking, crew.Payments, "TC-3", 903, "Refund a settled payment", cancellationToken);
        var lockedCase = await Case(crew.Acme, crew.Locked, crew.LockedSuite, "TC-4", 904, "In the locked project", cancellationToken);
        var umbraCase = await Case(crew.Umbra, crew.UmbraBanking, crew.UmbraSuite, "TC-1", 901, "Checkout with a saved card", cancellationToken);
        return new CaseAttachmentWorld(crew, caseA, caseB, caseC, lockedCase, umbraCase);
    }

    private Task<Guid> Case(Guid company, Guid project, Guid suite, string key, long keySeq, string title, CancellationToken cancellationToken) =>
        seed.CaseAsync(company, project, new CaseRow(key, keySeq, title) { SuiteId = suite, Automation = "AUTOMATED" }, cancellationToken);
}

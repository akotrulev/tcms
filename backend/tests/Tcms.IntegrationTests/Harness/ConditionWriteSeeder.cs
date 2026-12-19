namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The library, suites and cases of Java's <c>ConditionWriteEndpointTest</c> (plan 027 Q6), in the lifecycle crew's two companies (the lead holds
/// <c>library:manage</c> through Test Lead on Banking; the viewer is granted there too and holds none; the outsider is in Umbra; Locked is the sibling project the
/// lead holds no grant on). Banking's library: <c>Attached</c> (attached to <c>Case</c>, a stored <c>usage_count</c> of 99 against one live attachment),
/// <c>Retired</c>, <c>Second</c>; <c>Foreign</c> is Locked's. The suites are <c>Suite</c> (Payments, holding <c>Case</c>), <c>DeclineSuite</c> (Checkout, holding
/// <c>DeclineCase</c>, which imposes <c>SuiteAttachment</c> and the retired entry's <c>RetiredAttachment</c>) and <c>NeutralSuite</c> (Archive, holding no case, imposing
/// <c>ElsewhereAttachment</c>, an attachment of the same entry as <c>SuiteAttachment</c>). A fixture is a suite and a case of its own, never an attachment hung off a
/// shared folder: an attachment reaches every case beneath its suite.
/// </summary>
public sealed record ConditionWriteWorld(
    CaseLifecycleWorld Crew,
    Guid Attached,
    Guid Retired,
    Guid Foreign,
    Guid Second,
    Guid Suite,
    Guid DeclineSuite,
    Guid NeutralSuite,
    Guid Case,
    Guid DeclineCase,
    Guid SuiteAttachment,
    Guid ElsewhereAttachment,
    Guid RetiredAttachment);

public sealed class ConditionWriteSeeder(Seed seed)
{
    public async Task<ConditionWriteWorld> SeedAsync(CancellationToken cancellationToken)
    {
        var crew = await new CaseLifecycleSeeder(seed).SeedWithoutSuitesAsync("CW", cancellationToken);

        var attached = await seed.LibraryConditionAsync(
            crew.Acme, crew.Banking, "Log in as standard user", "PRE", "[\"Open the application\"]", false, cancellationToken);
        var retired = await seed.LibraryConditionAsync(
            crew.Acme, crew.Banking, "Log in as the old admin", "PRE", "[\"Open the legacy console\"]", true, cancellationToken);
        var foreign = await seed.LibraryConditionAsync(
            crew.Acme, crew.Locked, "A sibling project's entry", "PRE", "[\"Do something else\"]", false, cancellationToken);
        var second = await seed.LibraryConditionAsync(
            crew.Acme, crew.Banking, "Navigate to Billing", "PRE", "[\"Open the account menu\"]", false, cancellationToken);
        await seed.ConditionStoredUsageAsync(crew.Acme, attached, 99, cancellationToken);

        var suite = await seed.SuiteAsync(crew.Acme, crew.Banking, new SuiteRow("TS-1", 1, "Payments", "APPROVED"), cancellationToken);
        var declineSuite = await seed.SuiteAsync(crew.Acme, crew.Banking, new SuiteRow("TS-2", 2, "Checkout", "APPROVED"), cancellationToken);
        var neutralSuite = await seed.SuiteAsync(crew.Acme, crew.Banking, new SuiteRow("TS-3", 3, "Archive", "APPROVED"), cancellationToken);
        var caseId = await seed.CaseAsync(
            crew.Acme, crew.Banking, new CaseRow("TC-1", 1, "Refund a settled payment") { SuiteId = suite }, cancellationToken);
        var declineCase = await seed.CaseAsync(
            crew.Acme, crew.Banking, new CaseRow("TC-2", 2, "Check out as a guest") { SuiteId = declineSuite }, cancellationToken);
        await seed.CaseConditionAsync(crew.Acme, caseId, "PRE", 0, attached, null, cancellationToken);

        var suiteAttachment = await seed.SuiteConditionAsync(crew.Acme, declineSuite, "PRE", 0, second, null, cancellationToken);
        var elsewhereAttachment = await seed.SuiteConditionAsync(crew.Acme, neutralSuite, "PRE", 0, second, null, cancellationToken);
        var retiredAttachment = await seed.SuiteConditionAsync(crew.Acme, declineSuite, "PRE", 1, retired, null, cancellationToken);

        return new ConditionWriteWorld(
            crew, attached, retired, foreign, second, suite, declineSuite, neutralSuite, caseId, declineCase, suiteAttachment, elsewhereAttachment,
            retiredAttachment);
    }
}

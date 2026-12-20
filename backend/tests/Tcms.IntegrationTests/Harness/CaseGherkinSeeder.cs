namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The cases of Java's <c>CaseGherkinEndpointTest</c> (plan 027 Q5), filed in Banking's <c>Refunds</c> suite: the whole shape
/// (keywords, all three data spellings, a PRE and a POST condition, two tags), a numbered case with no keyword on any step, a
/// legacy case with no step row and a stored scenario, and one in the project nobody is granted.
/// </summary>
public sealed record CaseGherkinWorld(
    CaseLifecycleWorld Crew, Guid GherkinCase, Guid StructuredCase, Guid LegacyCase, Guid MobileCase, Guid Precondition);

public sealed class CaseGherkinSeeder(Seed seed)
{
    /// <summary>The scenario the legacy case stores: what <c>migrate-gherkin-source</c> has not reached yet.</summary>
    public const string LegacyBlob = "Feature: The ledger\n  Scenario: Not yet migrated\n    Given nothing has run yet\n";

    public async Task<CaseGherkinWorld> SeedAsync(CancellationToken cancellationToken)
    {
        var crew = await new CaseLifecycleSeeder(seed).SeedAsync("GH", cancellationToken);

        var gherkin = await seed.CaseAsync(
            crew.Acme,
            crew.Banking,
            new CaseRow("E3OLB-1", 1, "A refund lands on the ledger")
            {
                SuiteId = crew.Refunds,
                Objective = "the ledger is the record of what happened",
                StepFormat = "GHERKIN",
            },
            cancellationToken);
        await seed.CaseStepAsync(crew.Acme, gherkin, new StepRow(0, "GIVEN", "a captured payment of 100 EUR", TestData: "order-42"), cancellationToken);
        await seed.CaseStepAsync(crew.Acme, gherkin, new StepRow(1, "WHEN", "I refund it", DocString: "{\"amount\": 100}"), cancellationToken);
        await seed.CaseStepAsync(
            crew.Acme,
            gherkin,
            new StepRow(2, "THEN", "the ledger shows a credit", ExpectedResult: "the balance falls by 100", DataTableJson: "[[\"line\",\"amount\"],[\"credit\",\"100\"]]"),
            cancellationToken);
        await seed.CaseAutomationTagAsync(crew.Acme, gherkin, "smoke", cancellationToken);
        await seed.CaseAutomationTagAsync(crew.Acme, gherkin, "refunds", cancellationToken);

        var precondition = await seed.LibraryConditionAsync(
            crew.Acme,
            crew.Banking,
            "The operator is signed in",
            "PRE",
            "[\"Given the operator is signed in\",\"And the ledger is open\"]",
            false,
            cancellationToken);
        var postcondition = await seed.LibraryConditionAsync(
            crew.Acme, crew.Banking, "Reset the test payment data", "POST", "[\"Reset the test payment data\"]", false, cancellationToken);
        await seed.CaseConditionAsync(crew.Acme, gherkin, "PRE", 0, precondition, null, cancellationToken);
        await seed.CaseConditionAsync(crew.Acme, gherkin, "POST", 0, postcondition, null, cancellationToken);

        var structured = await seed.CaseAsync(
            crew.Acme, crew.Banking, new CaseRow("E3OLB-2", 2, "Reading the closing balance") { SuiteId = crew.Refunds }, cancellationToken);
        await seed.CaseStepAsync(crew.Acme, structured, new StepRow(0, null, "Open the ledger"), cancellationToken);
        await seed.CaseStepAsync(crew.Acme, structured, new StepRow(1, null, "Read the closing balance", ExpectedResult: "The balance is shown"), cancellationToken);

        var legacy = await seed.CaseAsync(
            crew.Acme,
            crew.Banking,
            new CaseRow("E3OLB-3", 3, "Not yet migrated") { SuiteId = crew.Refunds, StepFormat = "GHERKIN", GherkinSource = LegacyBlob },
            cancellationToken);

        var mobile = await seed.CaseAsync(
            crew.Acme,
            crew.Locked,
            new CaseRow("E3MOB-1", 4, "A case the caller may not reach") { SuiteId = crew.LockedSuite, StepFormat = "GHERKIN" },
            cancellationToken);
        await seed.CaseStepAsync(crew.Acme, mobile, new StepRow(0, "GIVEN", "the mobile app is open"), cancellationToken);

        return new CaseGherkinWorld(crew, gherkin, structured, legacy, mobile, precondition);
    }
}

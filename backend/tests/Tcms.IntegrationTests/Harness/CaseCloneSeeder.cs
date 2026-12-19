namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The case Java's <c>CaseCloneEndpointTest</c> clones in every test, and the two it must not reach. <c>Source</c> is the case the
/// Java built through the API, written here as rows (so the clone tests need no endpoint a later task ports, plan 027 D14): two steps,
/// the tags <c>regression</c> and <c>cart</c>, one classification value, one pre-condition from the library, an automation key, priority
/// HIGH, severity CRITICAL and 120 seconds. Its key is <c>TC-900</c>, so the clone's is the company's next, <c>TC-1</c>.
/// </summary>
public sealed record CaseCloneWorld(
    CaseLifecycleWorld Crew,
    Guid Source,
    Guid LockedCase,
    Guid UmbraCase);

public sealed class CaseCloneSeeder(Seed seed)
{
    public const string ConditionTitle = "The user is signed in";

    public async Task<CaseCloneWorld> SeedAsync(CancellationToken cancellationToken)
    {
        var crew = await new CaseLifecycleSeeder(seed).SeedAsync("CL", cancellationToken);

        var source = await seed.CaseAsync(
            crew.Acme,
            crew.Banking,
            new CaseRow("TC-900", 900, "Checkout with a saved card")
            {
                SuiteId = crew.Payments,
                Objective = "Prove the saved-card path.",
                Description = "Checks out with a stored card.",
                ExpectedOutcome = "The payment is captured.",
                Priority = "HIGH",
                Severity = "CRITICAL",
                EstimatedDurationSec = 120,
                Automation = "AUTOMATED",
                AutomationKey = "checkout.saved_card",
                CreatedBy = crew.Lead,
            },
            cancellationToken);
        await seed.CaseStepAsync(crew.Acme, source, new StepRow(0, null, "Open the basket"), cancellationToken);
        await seed.CaseStepAsync(crew.Acme, source, new StepRow(1, null, "Pay with the saved card", ExpectedResult: "Captured"), cancellationToken);
        await seed.CaseTagAsync(crew.Acme, source, "regression", cancellationToken);
        await seed.CaseTagAsync(crew.Acme, source, "cart", cancellationToken);
        await seed.CaseClassifiedByNameAsync(crew.Acme, source, "test_type", "Functional", cancellationToken);
        var condition = await seed.LibraryConditionAsync(
            crew.Acme, crew.Banking, ConditionTitle, "PRE", "[\"Sign in as a returning customer.\"]", false, cancellationToken);
        await seed.CaseConditionAsync(crew.Acme, source, "PRE", 0, condition, null, cancellationToken);

        var lockedCase = await seed.CaseAsync(
            crew.Acme, crew.Locked, new CaseRow("TC-990", 990, "In the locked project") { SuiteId = crew.LockedSuite }, cancellationToken);
        var umbraCase = await seed.CaseAsync(
            crew.Umbra, crew.UmbraBanking, new CaseRow("TC-990", 990, "Checkout with a saved card") { SuiteId = crew.UmbraSuite }, cancellationToken);

        return new CaseCloneWorld(crew, source, lockedCase, umbraCase);
    }
}

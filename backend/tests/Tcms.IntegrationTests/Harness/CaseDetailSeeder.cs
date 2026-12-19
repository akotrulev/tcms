namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The fixture of Java's <c>CaseDetailEndpointTest</c>. <c>full</c> sits in a suite that attaches eight conditions, written in
/// an order that disagrees with their positions: one attached twice (deduped), one opted out, one retired, one inline, one
/// attached as a precondition on the suite and a postcondition on the case, and the case's own four. Steps are written 3, 1, 2
/// and automation tags <c>@smoke</c> then <c>@regression</c>, because Postgres returns a small table in physical order and a
/// fixture written in the answer's order proves nothing. <c>bare</c> carries nothing, in a suite that attaches nothing, which
/// is the only fixture that can prove the empty shapes; <c>orphan</c> is live inside a soft-deleted suite. Java collapsed the
/// three-deep suite chain into the case's own suite (§98): a suite's conditions reach only the cases filed in it.
/// </summary>
public sealed class CaseDetailSeeder(Seed seed)
{
    public async Task<CaseDetailWorld> SeedAsync(CancellationToken cancellationToken)
    {
        var acme = await seed.NamedCompanyAsync("Acme", cancellationToken);
        var umbra = await seed.NamedCompanyAsync("Umbra", cancellationToken);
        var banking = await seed.NamedProjectAsync(acme, "DAOLB", "Online Banking", cancellationToken);
        var mobile = await seed.NamedProjectAsync(acme, "DAMOB", "Mobile App", cancellationToken);
        var umbraBanking = await seed.NamedProjectAsync(umbra, "DUOLB", "Online Banking", cancellationToken);

        var lead = await seed.AccountAsync($"lead@{acme:N}.test", "L. Lead", null, cancellationToken);
        var noGrant = await seed.AccountAsync($"nogrant@{acme:N}.test", "N. Grant", null, cancellationToken);
        var admin = await seed.AccountAsync($"admin@{acme:N}.test", "A. Admin", null, cancellationToken);
        var outsider = await seed.AccountAsync($"engineer@{umbra:N}.test", "O. Engineer", null, cancellationToken);
        await seed.MembershipAsync(acme, lead, "L. Lead of Acme", MembershipState.Active, cancellationToken);
        await seed.MembershipAsync(acme, noGrant, "N. Grant", MembershipState.Active, cancellationToken);
        await seed.MembershipAsync(acme, admin, "A. Admin", MembershipState.Active, cancellationToken);
        await seed.MembershipAsync(umbra, outsider, "O. Engineer", MembershipState.Active, cancellationToken);
        await seed.ProjectGrantAsync(acme, RoleIds.TestLead, lead, banking, cancellationToken);
        await seed.CompanyGrantAsync(acme, RoleIds.CompanyAdmin, admin, cancellationToken);
        await seed.ProjectGrantAsync(umbra, RoleIds.TestEngineer, outsider, umbraBanking, cancellationToken);

        await seed.CompanyDefaultsAsync(acme, cancellationToken);
        await seed.ProjectDefaultsAsync(acme, banking, cancellationToken);
        await seed.ProjectDefaultsAsync(acme, mobile, cancellationToken);
        await seed.CompanyDefaultsAsync(umbra, cancellationToken);
        await seed.ProjectDefaultsAsync(umbra, umbraBanking, cancellationToken);

        await seed.SuiteAsync(acme, banking, new SuiteRow("TS-1", 1, "Payments", "APPROVED"), cancellationToken);
        var refunds = await seed.SuiteAsync(acme, banking, new SuiteRow("TS-2", 2, "Refunds", "APPROVED"), cancellationToken);
        var partial = await seed.SuiteAsync(acme, banking, new SuiteRow("TS-3", 3, "Partial refunds", "APPROVED"), cancellationToken);
        var checkout = await seed.SuiteAsync(acme, banking, new SuiteRow("TS-4", 4, "Checkout", "APPROVED"), cancellationToken);
        var retiredSuite = await seed.SuiteAsync(acme, banking, new SuiteRow("TS-5", 5, "Retired folder", "APPROVED", Deleted: true), cancellationToken);
        var reporting = await seed.SuiteAsync(acme, banking, new SuiteRow("TS-7", 7, "Reporting", "APPROVED"), cancellationToken);
        var mobileSuite = await seed.SuiteAsync(acme, mobile, new SuiteRow("TS-6", 6, "Payments", "APPROVED"), cancellationToken);
        var umbraSuite = await seed.SuiteAsync(umbra, umbraBanking, new SuiteRow("TS-1", 1, "Payments", "APPROVED"), cancellationToken);

        var cases = new Dictionary<string, Guid>
        {
            ["full"] = await seed.CaseAsync(
                acme, banking,
                new CaseRow("TC-1", 1, "Full refund to card")
                {
                    SuiteId = partial,
                    Description = "Refunds the whole captured amount to the original card.",
                    Objective = "Prove a merchant can recover funds without manual intervention.",
                    ExpectedOutcome = "The payment reaches REFUNDED and the refundable balance is zero.",
                    Priority = "CRITICAL",
                    Severity = "HIGH",
                    EstimatedDurationSec = 240,
                    Lifecycle = "APPROVED",
                    Automation = "AUTOMATED",
                    AutomationKey = "com.example.payments.RefundIT#fullRefund",
                    OwnerId = lead,
                    CurrentVersionNo = 7,
                    LockVersion = 3,
                },
                cancellationToken),
            ["gherkin"] = await seed.CaseAsync(
                acme, banking,
                new CaseRow("TC-2", 2, "Partial refund rounding")
                {
                    SuiteId = refunds,
                    StepFormat = "GHERKIN",
                    GherkinSource = "Feature: Refunds\n\n  Scenario: Partial refund rounding\n"
                        + "    Given a settled payment of 10.01 EUR\n"
                        + "    When the merchant refunds half of it\n"
                        + "    Then the refunded amount rounds to 5.01 EUR",
                    Automation = "NOT_AUTOMATABLE",
                    NotAutomatableReason = "Requires a bank sandbox submission that cannot be triggered.",
                    OwnerId = lead,
                },
                cancellationToken),
            ["legacy"] = await seed.CaseAsync(
                acme, banking,
                new CaseRow("TC-9", 9, "Refund an expired authorisation")
                {
                    SuiteId = refunds,
                    StepFormat = "GHERKIN",
                    GherkinSource = "Feature: Refunds\n\n  Scenario: Expired authorisation\n"
                        + "    Given an authorisation that has expired\n"
                        + "    Then the refund is refused",
                    OwnerId = lead,
                },
                cancellationToken),
            ["bare"] = await seed.CaseAsync(
                acme, banking, new CaseRow("TC-3", 3, "Guest checkout") { SuiteId = reporting }, cancellationToken),
            ["bystander"] = await seed.CaseAsync(
                acme, banking, new CaseRow("TC-4", 4, "Checkout with saved card") { SuiteId = checkout, Priority = "LOW" }, cancellationToken),
            ["deleted"] = await seed.CaseAsync(
                acme, banking, new CaseRow("TC-5", 5, "Withdrawn case") { SuiteId = refunds, Priority = "LOW", Deleted = true }, cancellationToken),
            ["orphan"] = await seed.CaseAsync(
                acme, banking,
                new CaseRow("TC-6", 6, "Case in a retired folder") { SuiteId = retiredSuite, Priority = "HIGH", Lifecycle = "APPROVED" },
                cancellationToken),
            ["mobile"] = await seed.CaseAsync(
                acme, mobile,
                new CaseRow("TC-20", 20, "Mobile login") { SuiteId = mobileSuite, Priority = "HIGH", Lifecycle = "APPROVED" },
                cancellationToken),
            ["umbra"] = await seed.CaseAsync(
                umbra, umbraBanking,
                new CaseRow("TC-1", 1, "Full refund to card") { SuiteId = umbraSuite, Priority = "CRITICAL", Lifecycle = "APPROVED" },
                cancellationToken),
        };

        await seed.CaseFlakeAsync(acme, banking, cases["full"], new FlakeRow(12, 9, 4, "0.4444", true, lead, "Flaky on the payment gateway stub"), cancellationToken);
        await seed.CaseFlakeAsync(acme, banking, cases["gherkin"], new FlakeRow(3, 2, 1, null, false, null, null), cancellationToken);
        await seed.CaseFlakeAsync(acme, banking, cases["bystander"], new FlakeRow(40, 38, 0, "0.0000", false, null, null), cancellationToken);

        var banner = await seed.LibraryConditionAsync(acme, banking, "Accept the cookie banner", "PRE", """["Dismiss the consent dialog"]""", false, cancellationToken);
        var login = await seed.LibraryConditionAsync(acme, banking, "Log in as standard user", "PRE", """["Open the application", "Enter valid credentials"]""", false, cancellationToken);
        var declined = await seed.LibraryConditionAsync(acme, banking, "Confirm the terms and conditions", "PRE", """["Tick the acceptance box"]""", false, cancellationToken);
        var settled = await seed.LibraryConditionAsync(acme, banking, "Seed a settled payment", "PRE", """["Authorise 120.00 EUR", "Capture it"]""", false, cancellationToken);
        var reset = await seed.LibraryConditionAsync(acme, banking, "Reset the test payment data", "BOTH", """["Void any pending authorisations"]""", false, cancellationToken);
        var cleanup = await seed.LibraryConditionAsync(acme, banking, "Tidy up the merchant account", "POST", """["Remove the test merchant"]""", false, cancellationToken);
        var retiredCondition = await seed.LibraryConditionAsync(acme, banking, "Log in as the old admin", "PRE", """["Open the legacy console"]""", true, cancellationToken);
        var ownOnly = await seed.LibraryConditionAsync(acme, banking, "Check the merchant is verified", "PRE", """["Open the merchant record"]""", false, cancellationToken);

        var paymentsLogin = await seed.SuiteConditionAsync(acme, partial, "PRE", 1, login, null, cancellationToken);
        await seed.SuiteConditionAsync(acme, partial, "PRE", 0, banner, null, cancellationToken);
        var declinedAttachment = await seed.SuiteConditionAsync(acme, partial, "PRE", 2, declined, null, cancellationToken);
        await seed.SuiteConditionAsync(acme, partial, "POST", 0, cleanup, null, cancellationToken);
        await seed.SuiteConditionAsync(acme, partial, "PRE", 3, null, """["An ad-hoc step nobody gave a title"]""", cancellationToken);
        await seed.SuiteConditionAsync(acme, partial, "PRE", 4, settled, null, cancellationToken);
        await seed.SuiteConditionAsync(acme, partial, "PRE", 5, login, null, cancellationToken);
        await seed.SuiteConditionAsync(acme, partial, "PRE", 6, retiredCondition, null, cancellationToken);
        await seed.SuiteConditionAsync(acme, partial, "PRE", 7, reset, null, cancellationToken);
        await seed.SuiteConditionAsync(acme, checkout, "PRE", 0, declined, null, cancellationToken);

        await seed.CaseConditionAsync(acme, cases["full"], "PRE", 0, settled, null, cancellationToken);
        await seed.CaseConditionAsync(acme, cases["full"], "PRE", 1, ownOnly, null, cancellationToken);
        await seed.CaseConditionAsync(acme, cases["full"], "POST", 0, reset, null, cancellationToken);
        await seed.CaseConditionAsync(acme, cases["full"], "PRE", 2, null, """["Another untitled ad-hoc step"]""", cancellationToken);
        await seed.CaseOptOutAsync(acme, cases["full"], declinedAttachment, cancellationToken);

        await seed.CaseStepAsync(acme, cases["full"], new StepRow(3, null, "Confirm the balance is zero", null, "The refundable balance reads 0.00 EUR"), cancellationToken);
        var firstStep = await seed.CaseStepAsync(
            acme, cases["full"], new StepRow(1, null, "Open the settled payment", "card ending 4242", "The payment is listed as settled"), cancellationToken);
        await seed.CaseStepAsync(acme, cases["full"], new StepRow(2, null, "Request a full refund", "120.00 EUR", "The refund is accepted"), cancellationToken);
        await seed.CaseStepAsync(
            acme, cases["gherkin"],
            new StepRow(1, "GIVEN", "a settled payment of 10.01 EUR", DocString: "the payment was settled at 10.01 EUR"),
            cancellationToken);
        await seed.CaseStepAsync(
            acme, cases["gherkin"],
            new StepRow(2, "WHEN", "the merchant refunds half of it", DataTableJson: """[["half","rounds to"],["5.005","5.01"]]"""),
            cancellationToken);
        await seed.CaseStepAsync(acme, cases["gherkin"], new StepRow(3, "THEN", "the refunded amount rounds to 5.01 EUR"), cancellationToken);

        await seed.CaseAutomationTagAsync(acme, cases["full"], "@smoke", cancellationToken);
        await seed.CaseAutomationTagAsync(acme, cases["full"], "@regression", cancellationToken);
        await seed.CaseTagAsync(acme, cases["full"], "release-4.2", cancellationToken);

        return new CaseDetailWorld(
            acme, umbra, banking, mobile, umbraBanking, lead, noGrant, admin, outsider, partial, retiredSuite, login,
            paymentsLogin, firstStep, cases);
    }
}

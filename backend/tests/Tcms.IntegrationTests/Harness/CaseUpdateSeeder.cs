namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The ids of the world <see cref="CaseUpdateSeeder"/> wrote: two companies, Acme's Banking project (granted to the lead, the
/// engineer and the reader, an Automation Service) and Mobile project (granted to nobody) and Umbra's one, the five people, the suites, the Feature
/// values the classification tests name, the cases by their Java marker (<c>full</c>, <c>mobile</c>, <c>deleted</c>,
/// <c>other</c>, <c>stub</c>, <c>umbra</c>) and the steps.
/// </summary>
public sealed record CaseUpdateWorld(
    Guid Acme,
    Guid Umbra,
    Guid Banking,
    Guid Mobile,
    Guid UmbraBanking,
    Guid Lead,
    Guid Engineer,
    Guid Reader,
    Guid NoGrant,
    Guid Outsider,
    Guid Payments,
    Guid Refunds,
    Guid MobileSuite,
    Guid UmbraSuite,
    Guid Cards,
    Guid CardsThreeDSecure,
    Guid RetiredFeature,
    Guid MobileOnlyFeature,
    UpdateStepIds Steps,
    Guid StepOfAnotherCase,
    IReadOnlyDictionary<string, Guid> Cases);

/// <summary>
/// The fixture of Java's <c>CaseUpdateEndpointTest</c>, in two fresh companies per test. <c>full</c> is APPROVED at version 7
/// with lock version 3, owned by the lead, carries three steps written in an order that disagrees with their positions and
/// the two selection tags <c>@smoke</c> and <c>@regression</c>; <c>mobile</c> holds an automation key <c>full</c> must not be
/// allowed to claim; <c>deleted</c> is soft-deleted and still reserves its key; <c>other</c> owns a step no edit may adopt;
/// <c>stub</c> was created from a title alone and has no steps; <c>umbra</c> is another client's.
/// </summary>
public sealed class CaseUpdateSeeder(Seed seed)
{
    public async Task<CaseUpdateWorld> SeedAsync(CancellationToken cancellationToken)
    {
        var acme = await seed.NamedCompanyAsync("Acme", cancellationToken);
        var umbra = await seed.NamedCompanyAsync("Umbra", cancellationToken);
        var banking = await seed.NamedProjectAsync(acme, "EAOLB", "Online Banking", cancellationToken);
        var mobile = await seed.NamedProjectAsync(acme, "EAMOB", "Mobile App", cancellationToken);
        var umbraBanking = await seed.NamedProjectAsync(umbra, "EUOLB", "Online Banking", cancellationToken);

        var lead = await seed.AccountAsync($"lead@{acme:N}.test", "L. Lead", null, cancellationToken);
        var engineer = await seed.AccountAsync($"eng@{acme:N}.test", "E. Engineer", null, cancellationToken);
        var reader = await seed.AccountAsync($"reader@{acme:N}.test", "R. Reader", null, cancellationToken);
        var noGrant = await seed.AccountAsync($"nogrant@{acme:N}.test", "N. Grant", null, cancellationToken);
        var outsider = await seed.AccountAsync($"out@{umbra:N}.test", "O. Outsider", null, cancellationToken);
        await seed.MembershipAsync(acme, lead, "L. Lead of Acme", MembershipState.Active, cancellationToken);
        await seed.MembershipAsync(acme, engineer, "E. Engineer", MembershipState.Active, cancellationToken);
        await seed.MembershipAsync(acme, reader, "R. Reader", MembershipState.Active, cancellationToken);
        await seed.MembershipAsync(acme, noGrant, "N. Grant", MembershipState.Active, cancellationToken);
        await seed.MembershipAsync(umbra, outsider, "O. Outsider", MembershipState.Active, cancellationToken);
        await seed.ProjectGrantAsync(acme, RoleIds.Manager, lead, banking, cancellationToken);
        await seed.ProjectGrantAsync(acme, RoleIds.Member, engineer, banking, cancellationToken);
        await seed.ProjectGrantAsync(acme, RoleIds.AutomationService, reader, banking, cancellationToken); // 034: was Viewer. Automation Service: the only project grant left that reads without contributing.
        await seed.ProjectGrantAsync(umbra, RoleIds.Member, outsider, umbraBanking, cancellationToken);

        await seed.CompanyDefaultsAsync(acme, cancellationToken);
        await seed.ProjectDefaultsAsync(acme, banking, cancellationToken);
        await seed.ProjectDefaultsAsync(acme, mobile, cancellationToken);
        await seed.CompanyDefaultsAsync(umbra, cancellationToken);
        await seed.ProjectDefaultsAsync(umbra, umbraBanking, cancellationToken);

        var payments = await seed.SuiteAsync(acme, banking, new SuiteRow("TS-1", 1, "Payments", "APPROVED"), cancellationToken);
        var refunds = await seed.SuiteAsync(acme, banking, new SuiteRow("TS-2", 2, "Refunds", "APPROVED"), cancellationToken);
        var mobileSuite = await seed.SuiteAsync(acme, mobile, new SuiteRow("TS-3", 3, "Login", "APPROVED"), cancellationToken);
        var umbraSuite = await seed.SuiteAsync(umbra, umbraBanking, new SuiteRow("TS-1", 1, "Payments", "APPROVED"), cancellationToken);

        var cards = await seed.FeatureValueAsync(acme, banking, null, "Cards", "cards", null, 0, false, cancellationToken);
        var cardsThreeDSecure = await seed.FeatureValueAsync(acme, banking, cards, "3-D Secure", "cards.three_d_secure", null, 0, false, cancellationToken);
        var retiredFeature = await seed.FeatureValueAsync(acme, banking, null, "Cheques", "cheques", null, 0, true, cancellationToken);
        var mobileOnly = await seed.FeatureValueAsync(acme, mobile, null, "Biometrics", "biometrics", null, 0, false, cancellationToken);

        var cases = new Dictionary<string, Guid>
        {
            ["full"] = await seed.CaseAsync(
                acme, banking,
                Stored("TC-1", 1, "Full refund to card", refunds, "AUTOMATED", "com.example.payments.RefundIT#fullRefund", lead, 7),
                cancellationToken),
            ["mobile"] = await seed.CaseAsync(
                acme, mobile,
                Stored("TC-20", 20, "Mobile login", mobileSuite, "AUTOMATED", "com.example.mobile.LoginIT#taken", null, 1),
                cancellationToken),
            ["deleted"] = await seed.CaseAsync(
                acme, banking,
                Stored("TC-5", 5, "Withdrawn case", refunds, "AUTOMATED", "com.example.payments.WithdrawnIT#gone", null, 1) with { Deleted = true },
                cancellationToken),
            ["other"] = await seed.CaseAsync(
                acme, banking, Stored("TC-6", 6, "Another case", payments, "MANUAL", null, null, 1), cancellationToken),
            ["stub"] = await seed.CaseAsync(
                acme, banking, Stored("TC-7", 7, "A case somebody started", refunds, "MANUAL", null, lead, 1), cancellationToken),
            ["umbra"] = await seed.CaseAsync(
                umbra, umbraBanking,
                Stored("TC-1", 1, "RIVAL CO CONFIDENTIAL refund", umbraSuite, "MANUAL", null, null, 1),
                cancellationToken),
        };

        // Written in an order that disagrees with their positions, so an unordered read cannot come back right by accident.
        var three = await seed.CaseStepAsync(acme, cases["full"], new StepRow(2, null, "Submit"), cancellationToken);
        var one = await seed.CaseStepAsync(acme, cases["full"], new StepRow(0, null, "Open the refund screen"), cancellationToken);
        var two = await seed.CaseStepAsync(acme, cases["full"], new StepRow(1, null, "Enter the full amount"), cancellationToken);
        var ofAnotherCase = await seed.CaseStepAsync(acme, cases["other"], new StepRow(0, null, "Someone else's step"), cancellationToken);

        // Selection tags nothing in the product writes, so "echoing what was read is not a change" has something stored to echo.
        await seed.CaseAutomationTagAsync(acme, cases["full"], "@smoke", cancellationToken);
        await seed.CaseAutomationTagAsync(acme, cases["full"], "@regression", cancellationToken);

        return new CaseUpdateWorld(
            acme, umbra, banking, mobile, umbraBanking, lead, engineer, reader, noGrant, outsider, payments, refunds, mobileSuite, umbraSuite,
            cards, cardsThreeDSecure, retiredFeature, mobileOnly, new UpdateStepIds(one, two, three), ofAnotherCase, cases);
    }

    private static CaseRow Stored(
        string key, long keySeq, string title, Guid suiteId, string automation, string? automationKey, Guid? owner, int versionNo) =>
        new(key, keySeq, title)
        {
            SuiteId = suiteId,
            Priority = "CRITICAL",
            Severity = "HIGH",
            Lifecycle = "APPROVED",
            Automation = automation,
            AutomationKey = automationKey,
            OwnerId = owner,
            CurrentVersionNo = versionNo,
            LockVersion = 3,
        };
}

using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Billing;

/// <summary>
/// A draft is a query and an issued invoice is a record (plan 032 Q2): the port of the Java
/// <c>com.tcms.billing.InvoiceLifecycleTest</c>. Immutability is checked by doing what would break it, and an hour on an issued
/// invoice is never offered to a second draft. The Java matched a number's shape, not its year: the year is the year of issue.
/// </summary>
[TestFixture]
[Category("BothBackends")]
public sealed class InvoiceLifecycleTests : BothBackendsTest
{
    private const string FirstNumber = @"^INV-\d{4}-001$";

    private static readonly DateOnly AugustStart = new(2026, 8, 1);
    private static readonly DateOnly AugustEnd = new(2026, 8, 31);
    private static readonly DateOnly SeptemberStart = new(2026, 9, 1);
    private static readonly DateOnly SeptemberEnd = new(2026, 9, 30);
    private static readonly DateOnly WorkedInAugust = new(2026, 8, 12);
    private static readonly DateOnly WorkedInSeptember = new(2026, 9, 14);
    private static readonly DateTimeOffset Decided = new(2026, 8, 17, 9, 0, 0, TimeSpan.Zero);

    private BillingClient billing = null!;
    private Guid company;
    private Guid storefront;
    private Guid mira;
    private Guid tomas;
    private Guid client;
    private Guid issue;
    private BillingPeriodRow miraAugust = null!;
    private BillingPeriodRow miraSeptember = null!;

    [SetUp]
    public async Task SeedTheCompanyAsync()
    {
        company = await Seed.CompanyAsync(Cancellation);
        storefront = await Seed.TrackerProjectAsync(company, "INVS", "Acme Storefront", Cancellation);
        await Seed.TrackerProjectAsync(company, "INVL", "Acme Loyalty", Cancellation);
        var admin = await Seed.TrackerMemberAsync(company, "Ada Admin", Cancellation);
        await Seed.CompanyGrantAsync(company, RoleIds.CompanyAdmin, admin, Cancellation);
        mira = await Seed.TrackerMemberAsync(company, "Mira Sund", RoleIds.TestEngineer, [storefront], Cancellation);
        tomas = await Seed.TrackerMemberAsync(company, "Tomas Ek", RoleIds.TestEngineer, [storefront], Cancellation);
        client = await Seed.ClientAsync(company, "Acme Retail", "ACTIVE", Cancellation);
        await Seed.ClientContactAsync(company, client, "Anna Krogh", "invoices@acme.test", Cancellation);
        await Seed.AttachClientAsync(company, storefront, client, Cancellation);
        issue = await Seed.TimeIssueFactAsync(company, storefront, new TimeIssueRow("INVS-1", "Card capture"), Cancellation);
        miraAugust = new BillingPeriodRow(mira, AugustStart, AugustEnd, "APPROVED") { DecidedAt = Decided, DecidedBy = admin };
        miraSeptember = new BillingPeriodRow(mira, SeptemberStart, SeptemberEnd, "APPROVED") { DecidedAt = Decided, DecidedBy = admin };
        billing = Api.Billing(await IssuedSessionAsync(admin, company));
    }

    [Test]
    public async Task Should_KeepAnIssuedInvoicesLines_When_TheRateCardDoubles()
    {
        await Seed.PeriodWithIssueHoursAsync(company, miraAugust, storefront, issue, WorkedInAugust, 10.00m, Cancellation);
        var card = await billing.CreateRateCardAsync(BillingBodies.Card(client, "EUR", BillingBodies.AllRoles(78.00)), Cancellation);
        var drafted = await billing.DraftInvoiceAsync(BillingBodies.Draft(client, AugustStart, AugustEnd), Cancellation);
        var issued = await billing.IssueInvoiceAsync(drafted.Invoice.Id, Cancellation);

        await billing.UpdateRateCardAsync(card.Id, BillingBodies.Card(client, "EUR", BillingBodies.AllRoles(156.00)), Cancellation);
        var reread = await billing.InvoiceAsync(drafted.Invoice.Id, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(issued.Invoice.Number, Does.Match(FirstNumber));
            Assert.That(issued.Invoice.Status, Is.EqualTo(InvoiceStatus.ISSUED));
            Assert.That(issued.Lines.Select(line => line.Rate), Is.EqualTo(new[] { 78.0 }));
            Assert.That(reread.Lines, Is.EqualTo(issued.Lines));
            Assert.That(reread.Invoice.Total, Is.EqualTo(issued.Invoice.Total));
        });
    }

    [Test]
    public async Task Should_PriceALaterDraftAtTheNewRate_When_TheCardDoubledAfterAnIssue()
    {
        await Seed.PeriodWithIssueHoursAsync(company, miraAugust, storefront, issue, WorkedInAugust, 10.00m, Cancellation);
        var card = await billing.CreateRateCardAsync(BillingBodies.Card(client, "EUR", BillingBodies.AllRoles(78.00)), Cancellation);
        var august = await billing.DraftInvoiceAsync(BillingBodies.Draft(client, AugustStart, AugustEnd), Cancellation);
        await billing.IssueInvoiceAsync(august.Invoice.Id, Cancellation);
        await billing.UpdateRateCardAsync(card.Id, BillingBodies.Card(client, "EUR", BillingBodies.AllRoles(156.00)), Cancellation);
        await Seed.PeriodWithIssueHoursAsync(company, miraSeptember, storefront, issue, WorkedInSeptember, 4.00m, Cancellation);

        var september = await billing.DraftInvoiceAsync(BillingBodies.Draft(client, SeptemberStart, SeptemberEnd), Cancellation);
        var read = await billing.InvoiceAsync(september.Invoice.Id, Cancellation);

        Assert.That(read.Lines.Select(line => line.Rate), Is.EqualTo(new[] { 156.0 }));
    }

    [Test]
    public async Task Should_AnswerAConflictAndChangeNothing_When_AnIssuedInvoiceIsDiscarded()
    {
        await Seed.PeriodWithIssueHoursAsync(company, miraAugust, storefront, issue, WorkedInAugust, 10.00m, Cancellation);
        await billing.CreateRateCardAsync(BillingBodies.Card(client, "EUR", BillingBodies.AllRoles(78.00)), Cancellation);
        var drafted = await billing.DraftInvoiceAsync(BillingBodies.Draft(client, AugustStart, AugustEnd), Cancellation);
        await billing.IssueInvoiceAsync(drafted.Invoice.Id, Cancellation);

        var refused = await billing.DiscardInvoiceRawAsync(drafted.Invoice.Id, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), refused.Content);
        var read = await billing.InvoiceAsync(drafted.Invoice.Id, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(read.Invoice.Status, Is.EqualTo(InvoiceStatus.ISSUED));
            Assert.That(read.Invoice.Number, Does.Match(FirstNumber));
        });
    }

    [Test]
    public async Task Should_AnswerAConflict_When_AnInvoiceIsIssuedTwice()
    {
        await Seed.PeriodWithIssueHoursAsync(company, miraAugust, storefront, issue, WorkedInAugust, 10.00m, Cancellation);
        await billing.CreateRateCardAsync(BillingBodies.Card(client, "EUR", BillingBodies.AllRoles(78.00)), Cancellation);
        var drafted = await billing.DraftInvoiceAsync(BillingBodies.Draft(client, AugustStart, AugustEnd), Cancellation);
        await billing.IssueInvoiceAsync(drafted.Invoice.Id, Cancellation);

        var refused = await billing.IssueInvoiceRawAsync(drafted.Invoice.Id, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), refused.Content);
    }

    [Test]
    public async Task Should_OfferTheSameHoursAgain_When_ADraftIsDiscarded()
    {
        await Seed.PeriodWithIssueHoursAsync(company, miraAugust, storefront, issue, WorkedInAugust, 10.00m, Cancellation);
        await billing.CreateRateCardAsync(BillingBodies.Card(client, "EUR", BillingBodies.AllRoles(78.00)), Cancellation);
        var drafted = await billing.DraftInvoiceAsync(BillingBodies.Draft(client, AugustStart, AugustEnd), Cancellation);

        var discarded = await billing.DiscardInvoiceRawAsync(drafted.Invoice.Id, Cancellation);

        Assert.That(discarded.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), discarded.Content);
        var gone = await billing.InvoiceRawAsync(drafted.Invoice.Id, Cancellation);
        var again = await billing.DraftInvoiceAsync(BillingBodies.Draft(client, AugustStart, AugustEnd), Cancellation);
        var read = await billing.InvoiceAsync(again.Invoice.Id, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(gone.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), gone.Content);
            Assert.That(read.Lines.Select(line => line.Hours), Is.EqualTo(new[] { 10.0 }));
        });
    }

    [Test]
    public async Task Should_NeverOfferABilledHourAgain_When_ASiblingDraftIsReadAfterTheIssue()
    {
        await Seed.PeriodWithIssueHoursAsync(company, miraAugust, storefront, issue, WorkedInAugust, 10.00m, Cancellation);
        await billing.CreateRateCardAsync(BillingBodies.Card(client, "EUR", BillingBodies.AllRoles(78.00)), Cancellation);
        var first = await billing.DraftInvoiceAsync(BillingBodies.Draft(client, AugustStart, AugustEnd), Cancellation);
        var second = await billing.DraftInvoiceAsync(BillingBodies.Draft(client, AugustStart, AugustEnd), Cancellation);
        var before = await billing.InvoiceAsync(second.Invoice.Id, Cancellation);

        await billing.IssueInvoiceAsync(first.Invoice.Id, Cancellation);
        var after = await billing.InvoiceAsync(second.Invoice.Id, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(before.Lines, Has.Count.EqualTo(1));
            Assert.That(after.Lines, Is.Empty);
            Assert.That(after.Invoice.Total.Amount, Is.EqualTo(0.00));
            Assert.That(after.Excluded, Is.Empty);
        });
    }

    [Test]
    public async Task Should_CountAndNameBothExclusionBuckets_When_HoursAreUnapprovedAndUnpriced()
    {
        await Seed.PeriodWithIssueHoursAsync(company, miraAugust, storefront, issue, WorkedInAugust, 10.00m, Cancellation);
        await Seed.PeriodWithIssueHoursAsync(
            company,
            new BillingPeriodRow(tomas, AugustStart, AugustEnd, "SUBMITTED"),
            storefront,
            issue,
            WorkedInAugust,
            6.00m,
            Cancellation);
        await billing.CreateRateCardAsync(
            BillingBodies.Card(client, "EUR", BillingBodies.AllRoles(78.00, new DateOnly(2026, 12, 1))), Cancellation);

        var draft = await billing.DraftInvoiceAsync(BillingBodies.Draft(client, AugustStart, AugustEnd), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(draft.Lines, Is.Empty);
            Assert.That(
                draft.Excluded.Select(row => (row.Reason, row.Hours, row.Detail)),
                Is.EquivalentTo(new[]
                {
                    (ExcludedHoursReason.NOT_APPROVED, 6.0, "Tomas Ek 6h"),
                    (ExcludedHoursReason.NO_RATE, 10.0, "Mira Sund 10h"),
                }));
        });
    }

    [Test]
    public async Task Should_ExcludeNothing_When_EveryApprovedHourIsOnALine()
    {
        await Seed.PeriodWithIssueHoursAsync(company, miraAugust, storefront, issue, WorkedInAugust, 10.00m, Cancellation);
        await billing.CreateRateCardAsync(BillingBodies.Card(client, "EUR", BillingBodies.AllRoles(78.00)), Cancellation);

        var draft = await billing.DraftInvoiceAsync(BillingBodies.Draft(client, AugustStart, AugustEnd), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(draft.Excluded, Is.Empty);
            Assert.That(
                draft.Lines.Select(line => (line.Hours, line.Amount, line.AppliesTo)),
                Is.EqualTo(new[] { (10.0, new Money(780.00, "EUR"), "All roles") }));
        });
    }

    [Test]
    public async Task Should_ClaimOnlyThePeriodsApproval_When_ADraftListsItsEntries()
    {
        await Seed.PeriodWithIssueHoursAsync(company, miraAugust, storefront, issue, WorkedInAugust, 10.00m, Cancellation);
        await billing.CreateRateCardAsync(BillingBodies.Card(client, "EUR", BillingBodies.AllRoles(78.00)), Cancellation);

        var response = await billing.DraftInvoiceRawAsync(BillingBodies.Draft(client, AugustStart, AugustEnd), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
        var draft = ApiClient.Deserialize<InvoiceDetail>(response);
        var body = ApiClient.Body(response).ToLowerInvariant();
        Assert.Multiple(() =>
        {
            Assert.That(
                draft.Entries.Select(entry => (entry.PersonName, entry.SubjectKey, entry.SubjectTitle)),
                Is.EqualTo(new[] { ("Mira Sund", "INVS-1", "Card capture") }));
            Assert.That(
                draft.Entries.Select(entry => (entry.PeriodApprovedAt, entry.PeriodApprovedBy)),
                Is.EqualTo(new[] { (Decided, "Ada Admin") }));
            Assert.That(body, Does.Contain("periodapprovedby"));
            Assert.That(body, Does.Not.Contain("approvedbylead"));
            Assert.That(body, Does.Not.Contain("authorised"));
            Assert.That(body, Does.Not.Contain("authorized"));
        });
    }

    [Test]
    public async Task Should_KeepAMeetingOutOfTheDraft_When_ItSitsOnAnApprovedPeriod()
    {
        var august = await Seed.PeriodWithIssueHoursAsync(
            company, miraAugust, storefront, issue, WorkedInAugust, 10.00m, Cancellation);
        await billing.CreateRateCardAsync(BillingBodies.Card(client, "EUR", BillingBodies.AllRoles(78.00)), Cancellation);
        await Seed.NonIssueEntryAsync(company, new BillingEntryRow(august, mira, WorkedInAugust, 4.00m), "MEETING", Cancellation);

        var draft = await billing.DraftInvoiceAsync(BillingBodies.Draft(client, AugustStart, AugustEnd), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(draft.Lines.Select(line => line.Hours), Is.EqualTo(new[] { 10.0 }));
            Assert.That(draft.Excluded, Is.Empty);
        });
    }

    [Test]
    public async Task Should_FileAnErrorUnderClientId_When_TheClientHasNoRateCard()
    {
        await Seed.PeriodWithIssueHoursAsync(company, miraAugust, storefront, issue, WorkedInAugust, 10.00m, Cancellation);

        var refused = await billing.DraftInvoiceRawAsync(BillingBodies.Draft(client, AugustStart, AugustEnd), Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        Assert.That(ApiClient.ErrorFields(refused), Is.EqualTo(new[] { "clientId" }));
    }

    [Test]
    public async Task Should_CarryTheBillToAndThirtyDayTerms_When_AClientIsDrafted()
    {
        await Seed.PeriodWithIssueHoursAsync(company, miraAugust, storefront, issue, WorkedInAugust, 10.00m, Cancellation);
        await billing.CreateRateCardAsync(BillingBodies.Card(client, "EUR", BillingBodies.AllRoles(78.00)), Cancellation);

        var draft = await billing.DraftInvoiceAsync(BillingBodies.Draft(client, AugustStart, AugustEnd), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That((draft.BillTo?.Name, draft.BillTo?.Email), Is.EqualTo(("Anna Krogh", "invoices@acme.test")));
            Assert.That(draft.TermsDays, Is.EqualTo(30));
            Assert.That(draft.Invoice.Number, Is.Null);
        });
    }

    [Test]
    public async Task Should_FileAnErrorUnderPeriodEnd_When_ThePeriodEndsBeforeItStarts()
    {
        await billing.CreateRateCardAsync(BillingBodies.Card(client, "EUR", BillingBodies.AllRoles(78.00)), Cancellation);

        var refused = await billing.DraftInvoiceRawAsync(BillingBodies.Draft(client, AugustEnd, AugustStart), Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        Assert.That(ApiClient.ErrorFields(refused), Is.EqualTo(new[] { "periodEnd" }));
    }

    [Test]
    public async Task Should_ListTheDraftBesideTheIssuedInvoice_When_BothExist()
    {
        await Seed.PeriodWithIssueHoursAsync(company, miraAugust, storefront, issue, WorkedInAugust, 10.00m, Cancellation);
        await billing.CreateRateCardAsync(BillingBodies.Card(client, "EUR", BillingBodies.AllRoles(78.00)), Cancellation);
        var august = await billing.DraftInvoiceAsync(BillingBodies.Draft(client, AugustStart, AugustEnd), Cancellation);
        await billing.IssueInvoiceAsync(august.Invoice.Id, Cancellation);
        await Seed.PeriodWithIssueHoursAsync(company, miraSeptember, storefront, issue, WorkedInSeptember, 4.00m, Cancellation);
        await billing.DraftInvoiceAsync(BillingBodies.Draft(client, SeptemberStart, SeptemberEnd), Cancellation);

        var all = await billing.InvoicesAsync(null, Cancellation);
        var issued = await billing.InvoicesAsync(InvoiceStatus.ISSUED, Cancellation);

        Assert.That(all.Select(invoice => invoice.Status), Is.EqualTo(new[] { InvoiceStatus.DRAFT, InvoiceStatus.ISSUED }));
        Assert.That(issued, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(all.Select(invoice => invoice.Total.Amount), Is.EqualTo(new[] { 312.00, 780.00 }));
            Assert.That(issued[0].Number, Does.Match(FirstNumber));
        });
    }
}

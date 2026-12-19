using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Billing;

/// <summary>
/// A client's rows per month and the company's money per currency (plan 032 Q2): the port of the Java
/// <c>com.tcms.billing.ClientBillingSummaryTest</c>. As in the Java, the hours are worked in the current month — the target's, since
/// <c>draftableNow</c> is computed over the month of the day asked about.
/// </summary>
[TestFixture]
[Category("BothBackends")]
public sealed class ClientBillingSummaryTests : BothBackendsTest
{
    private static readonly DateTimeOffset Decided = new(2026, 1, 20, 9, 0, 0, TimeSpan.Zero);

    private BillingClient billing = null!;
    private CrmClient crm = null!;
    private Guid company;
    private Guid admin;
    private Guid jun;
    private Guid chfProject;
    private Guid eurClient;
    private Guid chfClient;
    private Guid chfIssue;
    private DateOnly monthStart;
    private DateOnly monthEnd;
    private DateOnly worked;

    [SetUp]
    public async Task SeedTheCompanyAsync()
    {
        var today = DateOnly.FromDateTime(TargetNow.UtcDateTime);
        monthStart = new DateOnly(today.Year, today.Month, 1);
        monthEnd = monthStart.AddMonths(1).AddDays(-1);
        // Never the first or the last day, so an off-by-one in a BETWEEN still finds the hour in the month.
        worked = monthStart.AddDays(9);
        company = await Seed.CompanyAsync(Cancellation);
        var eurProject = await Seed.TrackerProjectAsync(company, "CSE", "Acme Storefront", Cancellation);
        chfProject = await Seed.TrackerProjectAsync(company, "CSC", "Bergstrom Portal", Cancellation);
        admin = await Seed.TrackerMemberAsync(company, "Ada Admin", Cancellation);
        await Seed.CompanyGrantAsync(company, RoleIds.CompanyAdmin, admin, Cancellation);
        var mira = await Seed.TrackerMemberAsync(company, "Mira Sund", RoleIds.TestEngineer, [eurProject], Cancellation);
        // A second person: uq_timesheet_period allows one fortnight per person, so Mira cannot hold the CHF hours too.
        jun = await Seed.TrackerMemberAsync(company, "Jun Park", RoleIds.TestEngineer, [chfProject], Cancellation);
        eurClient = await Seed.ClientAsync(company, "Acme Retail", "ACTIVE", Cancellation);
        chfClient = await Seed.ClientAsync(company, "Bergstrom Health", "ACTIVE", Cancellation);
        await Seed.AttachClientAsync(company, eurProject, eurClient, Cancellation);
        await Seed.AttachClientAsync(company, chfProject, chfClient, Cancellation);
        var eurIssue = await Seed.TimeIssueFactAsync(company, eurProject, new TimeIssueRow("CSE-1", "Card capture"), Cancellation);
        chfIssue = await Seed.TimeIssueFactAsync(company, chfProject, new TimeIssueRow("CSC-1", "Referral intake"), Cancellation);
        await Seed.PeriodWithIssueHoursAsync(
            company,
            new BillingPeriodRow(mira, monthStart, monthEnd, "APPROVED") { DecidedAt = Decided, DecidedBy = admin },
            eurProject,
            eurIssue,
            worked,
            10.00m,
            Cancellation);
        var token = await IssuedSessionAsync(admin, company);
        billing = Api.Billing(token);
        crm = Api.Crm(token);
    }

    [Test]
    public async Task Should_RowTheMonthsHoursWithNoInvoice_When_NothingIsBilled()
    {
        var summary = await crm.BillingAsync(eurClient, Cancellation);

        Assert.That(summary.Rows, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(summary.ApprovedHoursToDate, Is.EqualTo(10.0));
            Assert.That(summary.ApprovedHoursThisQuarter, Is.EqualTo(10.0));
            Assert.That(summary.InvoiceCount, Is.Zero);
            Assert.That(summary.LastIssuedAt, Is.Null);
            Assert.That(summary.Rows[0].ProjectName, Is.EqualTo("Acme Storefront"));
            Assert.That(summary.Rows[0].ApprovedHours, Is.EqualTo(10.0));
            Assert.That(summary.Rows[0].InvoiceId, Is.Null);
            Assert.That(summary.Rows[0].InvoiceStatus, Is.Null);
            Assert.That(summary.Rows[0].Amount, Is.Null);
        });
    }

    [Test]
    public async Task Should_ShowADraftWithNoNumberAndNoAmount_When_TheMonthIsDrafted()
    {
        await billing.CreateRateCardAsync(BillingBodies.Card(eurClient, "EUR", BillingBodies.AllRoles(78.00)), Cancellation);
        await billing.DraftInvoiceAsync(BillingBodies.Draft(eurClient, monthStart, monthEnd), Cancellation);

        var summary = await crm.BillingAsync(eurClient, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(
                summary.Rows.Select(row => (row.InvoiceStatus, row.InvoiceNumber, row.Amount)),
                Is.EqualTo(new[] { ((InvoiceStatus?)InvoiceStatus.DRAFT, (string?)null, (Money?)null) }));
            Assert.That(summary.InvoiceCount, Is.Zero);
        });
    }

    [Test]
    public async Task Should_ShowTheNumberAndTheAmount_When_TheMonthsInvoiceIsIssued()
    {
        await billing.CreateRateCardAsync(BillingBodies.Card(eurClient, "EUR", BillingBodies.AllRoles(78.00)), Cancellation);
        var drafted = await billing.DraftInvoiceAsync(BillingBodies.Draft(eurClient, monthStart, monthEnd), Cancellation);
        await billing.IssueInvoiceAsync(drafted.Invoice.Id, Cancellation);

        var summary = await crm.BillingAsync(eurClient, Cancellation);

        Assert.That(summary.Rows, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(summary.InvoiceCount, Is.EqualTo(1));
            Assert.That(summary.LastIssuedAt, Is.Not.Null);
            Assert.That(summary.Rows[0].InvoiceStatus, Is.EqualTo(InvoiceStatus.ISSUED));
            Assert.That(summary.Rows[0].InvoiceNumber, Is.Not.Null);
            Assert.That(summary.Rows[0].Amount, Is.EqualTo(new Money(780.00, "EUR")));
        });
    }

    [Test]
    public async Task Should_AnswerNotFound_When_TheCompanyHasNoSuchClient()
    {
        var response = await crm.BillingRawAsync(Ids.NewId(), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
    }

    [Test]
    public async Task Should_ReportOneFigurePerCurrency_When_TwoClientsAreBilledInTwo()
    {
        await Seed.PeriodWithIssueHoursAsync(
            company,
            new BillingPeriodRow(jun, monthStart, monthEnd, "APPROVED") { DecidedAt = Decided, DecidedBy = admin },
            chfProject,
            chfIssue,
            worked,
            4.00m,
            Cancellation);
        await billing.CreateRateCardAsync(BillingBodies.Card(eurClient, "EUR", BillingBodies.AllRoles(78.00)), Cancellation);
        await billing.CreateRateCardAsync(BillingBodies.Card(chfClient, "CHF", BillingBodies.AllRoles(120.00)), Cancellation);

        var summary = await billing.SummaryAsync(worked, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(summary.DraftableNow, Is.EqualTo(new[] { new Money(480.00, "CHF"), new Money(780.00, "EUR") }));
            Assert.That(summary.InvoicedYearToDate, Is.Empty);
            Assert.That(summary.ClientsBilled, Is.Zero);
            Assert.That(summary.UnapprovedHours, Is.EqualTo(0.00));
        });
    }

    [Test]
    public async Task Should_KeepTheHoursDraftable_When_TheMonthHasAnOpenDraft()
    {
        await billing.CreateRateCardAsync(BillingBodies.Card(eurClient, "EUR", BillingBodies.AllRoles(78.00)), Cancellation);
        await billing.DraftInvoiceAsync(BillingBodies.Draft(eurClient, monthStart, monthEnd), Cancellation);

        var summary = await billing.SummaryAsync(worked, Cancellation);

        Assert.That(summary.DraftableNow.Select(money => money.Amount), Is.EqualTo(new[] { 780.00 }));
    }

    [Test]
    public async Task Should_MoveTheMoneyToInvoicedYearToDate_When_TheDraftIsIssued()
    {
        await billing.CreateRateCardAsync(BillingBodies.Card(eurClient, "EUR", BillingBodies.AllRoles(78.00)), Cancellation);
        var drafted = await billing.DraftInvoiceAsync(BillingBodies.Draft(eurClient, monthStart, monthEnd), Cancellation);
        await billing.IssueInvoiceAsync(drafted.Invoice.Id, Cancellation);

        var summary = await billing.SummaryAsync(worked, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(summary.DraftableNow, Is.Empty);
            Assert.That(summary.InvoicedYearToDate, Is.EqualTo(new[] { new Money(780.00, "EUR") }));
            Assert.That(summary.ClientsBilled, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task Should_ReportUnapprovedHoursAsAPlainNumber_When_NoClientHasACard()
    {
        await Seed.PeriodWithIssueHoursAsync(
            company,
            new BillingPeriodRow(jun, monthStart, monthEnd, "SUBMITTED"),
            chfProject,
            chfIssue,
            worked,
            6.00m,
            Cancellation);

        var summary = await billing.SummaryAsync(worked, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(summary.UnapprovedHours, Is.EqualTo(6.0));
            Assert.That(summary.DraftableNow, Is.Empty);
        });
    }
}

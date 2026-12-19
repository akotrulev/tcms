using System.Globalization;
using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Billing;

/// <summary>
/// The invoice and summary paths that no Java case drives (plan 032 B6): the number's year, the list's client filter, the 404s and
/// refusals, the budget effect, what a deleted card or contact leaves, and two issues that collide over a number or an hour.
/// </summary>
[TestFixture]
[Category("BothBackends")]
public sealed class InvoiceEndpointTests : BothBackendsTest
{
    private static readonly DateOnly AugustStart = new(2026, 8, 1);
    private static readonly DateOnly AugustEnd = new(2026, 8, 31);
    private static readonly DateOnly SeptemberEnd = new(2026, 9, 30);
    private static readonly DateOnly Worked = new(2026, 8, 12);

    private BillingClient billing = null!;
    private CrmClient crm = null!;
    private string session = null!;
    private Guid company;
    private Guid storefront;
    private Guid portal;
    private Guid acme;
    private Guid globex;
    private Guid admin;
    private Guid mira;
    private Guid issue;

    [SetUp]
    public async Task SeedTheCompanyAsync()
    {
        company = await Seed.CompanyAsync(Cancellation);
        storefront = await Seed.TrackerProjectAsync(company, "IEA", "Acme Storefront", Cancellation);
        portal = await Seed.TrackerProjectAsync(company, "IEP", "Acme Portal", Cancellation);
        admin = await Seed.TrackerMemberAsync(company, "Ada Admin", Cancellation);
        await Seed.CompanyGrantAsync(company, RoleIds.CompanyAdmin, admin, Cancellation);
        mira = await Seed.TrackerMemberAsync(company, "Mira Sund", RoleIds.TestEngineer, [storefront, portal], Cancellation);
        acme = await Seed.ClientAsync(company, "Acme Retail", "ACTIVE", Cancellation);
        globex = await Seed.ClientAsync(company, "Globex", "ACTIVE", Cancellation);
        await Seed.AttachClientAsync(company, storefront, acme, Cancellation);
        await Seed.AttachClientAsync(company, portal, acme, Cancellation);
        issue = await Seed.TimeIssueFactAsync(company, storefront, new TimeIssueRow("IEA-1", "Card capture"), Cancellation);
        session = await IssuedSessionAsync(admin, company);
        billing = Api.Billing(session);
        crm = Api.Crm(session);
    }

    [Test]
    public async Task Should_NumberInTheYearOfIssue_When_TwoInvoicesOfAnEarlierPeriodAreIssued()
    {
        await CardAsync(acme, 78.00);
        var first = await DraftAsync(acme);
        var second = await DraftAsync(acme);

        var numbers = new[]
        {
            (await billing.IssueInvoiceAsync(first.Invoice.Id, Cancellation)).Invoice.Number,
            (await billing.IssueInvoiceAsync(second.Invoice.Id, Cancellation)).Invoice.Number,
        };

        Assert.That(numbers, Is.EqualTo(new[] { Number(1), Number(2) }));
    }

    [Test]
    public async Task Should_ListOneClientsInvoices_When_TheListNamesIt()
    {
        await CardAsync(acme, 78.00);
        await CardAsync(globex, 90.00);
        await DraftAsync(acme);
        await DraftAsync(globex);

        var filtered = await ListAsync($"clientId={globex:D}");
        var unknownStatus = await ListAsync("status=PAID");
        var lowerCase = await ListAsync("status=issued");

        Assert.Multiple(() =>
        {
            Assert.That(filtered.Select(invoice => invoice.Client.Name), Is.EqualTo(new[] { "Globex" }));
            Assert.That(unknownStatus, Has.Count.EqualTo(2));
            Assert.That(lowerCase, Is.Empty);
        });
    }

    [Test]
    public async Task Should_TotalEachDraftByItsOwnPeriodAndClient_When_SeveralAreListed()
    {
        await CardAsync(acme, 78.00);
        await CardAsync(globex, 90.00);
        var period = await HoursAsync(storefront, 10.00m);
        await Seed.IssueEntryAsync(
            company, new BillingEntryRow(period, mira, new DateOnly(2026, 9, 2), 4.00m), storefront, issue, Cancellation);
        await DraftAsync(acme);
        await DraftAsync(globex);
        await billing.DraftInvoiceAsync(BillingBodies.Draft(acme, new DateOnly(2026, 9, 1), SeptemberEnd), Cancellation);

        var listed = await ListAsync("status=DRAFT");

        Assert.That(
            listed.Select(invoice => (invoice.Client.Name, invoice.Total.Amount, invoice.LineCount, invoice.ApprovedHours)),
            Is.EquivalentTo(new[]
            {
                ("Acme Retail", 312.0, 1, 4.0),
                ("Acme Retail", 780.0, 1, 10.0),
                ("Globex", 0.0, 0, 0.0),
            }));
    }

    [TestCase("/api/v1/invoices?clientId=acme")]
    [TestCase("/api/v1/billing/summary?on=12.08.2026")]
    public async Task Should_RefuseTheQuery_When_ItCannotBeRead(string path) =>
        Assert.That((await SendAsync(new RestRequest(path))).StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));

    [Test]
    public async Task Should_AnswerNotFound_When_TheInvoiceIsNotThere()
    {
        var read = await billing.InvoiceRawAsync(Ids.NewId(), Cancellation);
        var issued = await billing.IssueInvoiceRawAsync(Ids.NewId(), Cancellation);
        var discarded = await billing.DiscardInvoiceRawAsync(Ids.NewId(), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(read.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), read.Content);
            Assert.That(issued.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), issued.Content);
            Assert.That(discarded.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), discarded.Content);
        });
    }

    [Test]
    public async Task Should_FileUnderTheField_When_ADraftBodyIsRefused()
    {
        await CardAsync(acme, 78.00);

        var noClient = await billing.DraftInvoiceRawAsync(BillingBodies.Draft(Ids.NewId(), AugustStart, AugustEnd), Cancellation);
        var noDates = await PostAsync($$"""{"clientId":"{{acme:D}}"}""");
        var negativeTerms = await PostAsync(
            $$"""{"clientId":"{{acme:D}}","periodStart":"2026-08-01","periodEnd":"2026-08-31","termsDays":-1}""");
        var onReceipt = await PostAsync(
            $$"""{"clientId":"{{acme:D}}","periodStart":"2026-08-01","periodEnd":"2026-08-31","termsDays":0}""");

        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.FieldErrors(noClient, "clientId"), Is.EqualTo(new[] { "That client does not exist." }));
            Assert.That(
                ApiClient.FieldErrors(noDates, "periodStart"),
                Is.EqualTo(new[] { "An invoice covers a period, so it needs both dates." }));
            Assert.That(
                ApiClient.FieldErrors(negativeTerms, "termsDays"), Is.EqualTo(new[] { "Payment terms cannot be negative." }));
            Assert.That(ApiClient.Deserialize<InvoiceDetail>(onReceipt).TermsDays, Is.Zero, onReceipt.Content);
        });
    }

    [Test]
    public async Task Should_ShowTheBudgetsOfTheBilledProjectsAlone_When_AnInvoiceIsRead()
    {
        await CardAsync(acme, 100.00);
        await HoursAsync(storefront, 10.00m);
        await billing.SetBudgetAsync(storefront, BillingBodies.HoursBudget(40), Cancellation);
        await billing.SetBudgetAsync(portal, BillingBodies.HoursBudget(8), Cancellation);

        var draft = await DraftAsync(acme);
        var issued = await billing.IssueInvoiceAsync(draft.Invoice.Id, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(
                draft.BudgetEffect.Select(budget => (budget.ProjectKey, budget.BurnPercent)),
                Is.EqualTo(new[] { ("IEA", (double?)25.0) }));
            Assert.That(issued.BudgetEffect.Select(budget => budget.ProjectKey), Is.EqualTo(new[] { "IEA" }));
        });
    }

    /// <summary>
    /// The draft's lines are ordered by project name and then rate. The issued ones are compared as a set: the Java reads them by
    /// <c>created_at</c>, which every line of one issue shares (<see cref="InvoiceStoredOrderTests"/> holds the order here).
    /// </summary>
    [Test]
    public async Task Should_KeepTheDraftsLines_When_TwoProjectsAndTwoRatesAreIssued()
    {
        await billing.CreateRateCardAsync(
            BillingBodies.Card(acme, "EUR", BillingBodies.AllRoles(80.00), BillingBodies.Person(mira, 120.00)), Cancellation);
        var period = await HoursAsync(storefront, 2.00m);
        await Seed.IssueEntryAsync(company, new BillingEntryRow(period, mira, Worked, 1.00m), portal, issue, Cancellation);
        await Seed.IssueEntryAsync(
            company, new BillingEntryRow(period, admin, Worked.AddDays(1), 3.00m), storefront, issue, Cancellation);

        var draft = await DraftAsync(acme);
        var issued = await billing.IssueInvoiceAsync(draft.Invoice.Id, Cancellation);

        var expected = new[]
        {
            ("Acme Portal", "Mira Sund", 120.0, 120.0),
            ("Acme Storefront", "Mira Sund", 120.0, 240.0),
            ("Acme Storefront", "All roles", 80.0, 240.0),
        };
        Assert.Multiple(() =>
        {
            Assert.That(
                draft.Lines.Select(line => (line.ProjectName, line.AppliesTo, line.Rate, line.Amount.Amount)), Is.EqualTo(expected));
            Assert.That(
                issued.Lines.Select(line => (line.ProjectName, line.AppliesTo, line.Rate, line.Amount.Amount)),
                Is.EquivalentTo(expected));
            Assert.That(issued.Invoice.Total.Amount, Is.EqualTo(600.0));
            Assert.That(issued.Invoice.LineCount, Is.EqualTo(3));
            Assert.That(issued.Invoice.ApprovedHours, Is.EqualTo(6.0));
            Assert.That(issued.Invoice.IssuedBy, Is.EqualTo("Ada Admin"));
            Assert.That(issued.Entries, Is.EquivalentTo(draft.Entries));
        });
    }

    [Test]
    public async Task Should_CountEveryHourAsUnpriced_When_TheCardIsDeletedUnderADraft()
    {
        var card = await CardAsync(acme, 78.00);
        await HoursAsync(storefront, 10.00m);
        var draft = await DraftAsync(acme);

        await billing.DeleteRateCardRawAsync(card.Id, Cancellation);
        var read = await billing.InvoiceAsync(draft.Invoice.Id, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(read.Lines, Is.Empty);
            Assert.That(
                read.Excluded.Select(row => (row.Reason, row.Detail)),
                Is.EqualTo(new[] { (ExcludedHoursReason.NO_RATE, "Mira Sund 10h") }));
        });
    }

    [Test]
    public async Task Should_AddressNobody_When_TheClientHasNoContact()
    {
        await CardAsync(acme, 78.00);

        var draft = await DraftAsync(acme);

        Assert.That(draft.BillTo, Is.Null);
    }

    [Test]
    public async Task Should_CountAYearsInvoicesInThatYearAlone_When_AnotherDayIsAsked()
    {
        await CardAsync(acme, 100.00);
        await HoursAsync(storefront, 10.00m);
        var draft = await DraftAsync(acme);
        await billing.IssueInvoiceAsync(draft.Invoice.Id, Cancellation);

        var thisYear = await billing.SummaryAsync(new DateOnly(TargetNow.UtcDateTime.Year, 1, 1), Cancellation);
        var yearBefore = await billing.SummaryAsync(new DateOnly(TargetNow.UtcDateTime.Year - 1, 12, 31), Cancellation);
        var lastDay = await billing.SummaryAsync(new DateOnly(9999, 12, 31), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(thisYear.InvoicedYearToDate, Is.EqualTo(new[] { new Money(1000.00, "EUR") }));
            Assert.That(thisYear.ClientsBilled, Is.EqualTo(1));
            Assert.That(yearBefore.InvoicedYearToDate, Is.Empty);
            Assert.That(yearBefore.ClientsBilled, Is.Zero);
            Assert.That(lastDay.InvoicedYearToDate, Is.Empty);
        });
    }

    [Test]
    public async Task Should_NameTheSameInvoiceOnBothMonths_When_ItsPeriodStraddlesThem()
    {
        await CardAsync(acme, 100.00);
        var period = await HoursAsync(storefront, 2.00m);
        await Seed.IssueEntryAsync(
            company, new BillingEntryRow(period, mira, new DateOnly(2026, 9, 2), 3.00m), storefront, issue, Cancellation);
        var draft = await billing.DraftInvoiceAsync(BillingBodies.Draft(acme, AugustStart, SeptemberEnd), Cancellation);
        var issued = await billing.IssueInvoiceAsync(draft.Invoice.Id, Cancellation);

        var summary = await crm.BillingAsync(acme, Cancellation);

        Assert.That(
            summary.Rows.Select(row => (row.PeriodLabel, row.InvoiceNumber, row.ApprovedHours, row.Amount)),
            Is.EqualTo(new[]
            {
                ("Sep 2026", issued.Invoice.Number, 3.0, (Money?)new Money(500.00, "EUR")),
                ("Aug 2026", issued.Invoice.Number, 2.0, (Money?)new Money(500.00, "EUR")),
            }));
    }

    /// <summary>
    /// Another issue holds number 1 and has not committed: this one computes the same number, waits, is refused and is tried
    /// again (plan 032 D4).
    /// </summary>
    [Test]
    public async Task Should_TakeTheNextNumber_When_AnotherIssueTakesTheSameOne()
    {
        await CardAsync(acme, 78.00);
        await HoursAsync(storefront, 10.00m);
        var draft = await DraftAsync(acme);
        await using var other = await HoldIssuedAsync(1);

        var issuing = billing.IssueInvoiceRawAsync(draft.Invoice.Id, Cancellation);
        await other.AwaitWaitersAsync(1, issuing, Cancellation);
        await other.CommitAsync(Cancellation);
        var response = await issuing;

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        Assert.That(ApiClient.Deserialize<InvoiceDetail>(response).Invoice.Number, Is.EqualTo(Number(2)));
    }

    /// <summary>Another issue holds the hour and has not committed: the retry no longer finds it and issues without it.</summary>
    [Test]
    public async Task Should_IssueWithoutTheHour_When_AnotherInvoiceTakesItFirst()
    {
        await CardAsync(acme, 78.00);
        var period = await Seed.TimesheetPeriodAsync(company, ApprovedAugust(), Cancellation);
        var entry = await Seed.IssueEntryAsync(
            company, new BillingEntryRow(period, mira, Worked, 10.00m), storefront, issue, Cancellation);
        var draft = await DraftAsync(acme);
        await using var other = await HoldIssuedAsync(50, entry);

        var issuing = billing.IssueInvoiceRawAsync(draft.Invoice.Id, Cancellation);
        await other.AwaitWaitersAsync(1, issuing, Cancellation);
        await other.CommitAsync(Cancellation);
        var response = await issuing;

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var issued = ApiClient.Deserialize<InvoiceDetail>(response);
        Assert.Multiple(() =>
        {
            Assert.That(draft.Lines, Has.Count.EqualTo(1));
            Assert.That(issued.Lines, Is.Empty);
            Assert.That(issued.Invoice.Total.Amount, Is.Zero);
            Assert.That(issued.Invoice.Number, Is.EqualTo(Number(51)));
        });
    }

    /// <summary>One retry and no more: the second collision is the server's own failure, on either backend.</summary>
    [Test]
    public async Task Should_FailAndLeaveTheDraft_When_TheSecondAttemptCollidesToo()
    {
        await CardAsync(acme, 78.00);
        var draft = await DraftAsync(acme);
        await using var first = await HoldIssuedAsync(1);
        await using var second = await HoldIssuedAsync(2);

        var issuing = billing.IssueInvoiceRawAsync(draft.Invoice.Id, Cancellation);
        await first.AwaitWaitersAsync(1, issuing, Cancellation);
        await first.CommitAsync(Cancellation);
        await second.AwaitWaitersAsync(1, issuing, Cancellation);
        await second.CommitAsync(Cancellation);
        var response = await issuing;

        var stored = await billing.InvoiceAsync(draft.Invoice.Id, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.InternalServerError), response.Content);
            Assert.That(stored.Invoice.Status, Is.EqualTo(InvoiceStatus.DRAFT));
        });
    }

    private static string Number(int seq) =>
        string.Create(CultureInfo.InvariantCulture, $"INV-{TargetNow.UtcDateTime.Year}-{seq:000}");

    private BillingPeriodRow ApprovedAugust() => new(mira, AugustStart, AugustEnd, "APPROVED")
    {
        DecidedAt = new DateTimeOffset(2026, 8, 17, 9, 0, 0, TimeSpan.Zero),
        DecidedBy = admin,
    };

    private Task<Guid> HoursAsync(Guid project, decimal hours) =>
        Seed.PeriodWithIssueHoursAsync(company, ApprovedAugust(), project, issue, Worked, hours, Cancellation);

    private Task<RateCard> CardAsync(Guid client, double rate) =>
        billing.CreateRateCardAsync(BillingBodies.Card(client, "EUR", BillingBodies.AllRoles(rate)), Cancellation);

    private Task<InvoiceDetail> DraftAsync(Guid client) =>
        billing.DraftInvoiceAsync(BillingBodies.Draft(client, AugustStart, AugustEnd), Cancellation);

    private async Task<List<Invoice>> ListAsync(string query) =>
        ApiClient.Deserialize<List<Invoice>>(await SendAsync(new RestRequest($"/api/v1/invoices?{query}")));

    private Task<RestResponse> PostAsync(string json) =>
        SendAsync(new RestRequest("/api/v1/invoices", Method.Post).AddStringBody(json, ContentType.Json));

    private Task<RestResponse> SendAsync(RestRequest request) =>
        Api.ExecuteAsync(request.AddHeader("Authorization", $"Bearer {session}"), Cancellation);

    /// <summary>
    /// An issued invoice of the other client, numbered <paramref name="seq"/> and left uncommitted, with a line billing
    /// <paramref name="timeEntry"/> when one is given.
    /// </summary>
    private Task<RunRowLock> HoldIssuedAsync(int seq, Guid? timeEntry = null)
    {
        var invoice = Ids.NewId();
        var line = Ids.NewId();
        var header = string.Create(
            CultureInfo.InvariantCulture,
            $"""
            INSERT INTO invoice (id, company_id, client_id, seq, number, period_start, period_end, status, currency,
                                 total_amount, issued_at)
            SELECT '{invoice:D}', company_id, id, {seq}, 'HELD-{seq}', DATE '2000-01-01', DATE '2000-01-31', 'ISSUED', 'EUR', 0, now()
              FROM client WHERE id = @run
            """);
        var sql = timeEntry is { } entry
            ? $"""
               WITH header AS ({header} RETURNING id, company_id),
               line AS (
                   INSERT INTO invoice_line (id, company_id, invoice_id, project_id, scope, applies_to, hours, rate_applied, amount)
                   SELECT '{line:D}', company_id, id, '{storefront:D}', 'ALL_ROLES', 'All roles', 1, 1, 1 FROM header
                   RETURNING id, company_id)
               INSERT INTO invoice_line_entry (id, company_id, invoice_line_id, time_entry_id, spent_on, hours, person_name,
                                               approved_at, approved_by)
               SELECT '{Ids.NewId():D}', company_id, id, '{entry:D}', DATE '2026-08-12', 1, 'Held', now(), 'Held' FROM line
               """
            : header;
        return RunRowLock.HoldAsync(Suite.OwnerConnectionString, company, globex, sql, Cancellation);
    }
}

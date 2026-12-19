using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Billing;

/// <summary>
/// The rate card, budget and expense paths that no Java case drives (plan 032 B5): the expense list and its window, clearing a
/// budget, the list's client filter, the 404s and the refusals the server makes of a request's shape.
/// </summary>
[TestFixture]
[Category("BothBackends")]
public sealed class BillingEndpointTests : BothBackendsTest
{
    private static readonly DateOnly WorkedDay = new(2026, 6, 15);

    private BillingClient fin = null!;
    private BillingClient admin = null!;
    private string financeSession = null!;
    private Guid company;
    private Guid project;
    private Guid otherProject;
    private Guid acme;
    private Guid globex;
    private Guid worker;
    private Guid issue;
    private Guid administrator;

    [SetUp]
    public async Task SeedTheCompanyAsync()
    {
        company = await Seed.CompanyAsync(Cancellation);
        project = await Seed.TrackerProjectAsync(company, "ENDA", "Acme Storefront", Cancellation);
        otherProject = await Seed.TrackerProjectAsync(company, "ENDG", "Globex Portal", Cancellation);
        acme = await Seed.ClientAsync(company, "Acme Retail", "ACTIVE", Cancellation);
        globex = await Seed.ClientAsync(company, "Globex", "ACTIVE", Cancellation);
        await Seed.AttachClientAsync(company, project, acme, Cancellation);
        await Seed.AttachClientAsync(company, otherProject, globex, Cancellation);
        worker = await Seed.TrackerMemberAsync(company, "Wim Worker", Cancellation);
        var finance = await Seed.TrackerMemberAsync(company, "Fin Ance", Cancellation);
        await Seed.CompanyGrantAsync(company, RoleIds.Finance, finance, Cancellation);
        administrator = await Seed.TrackerMemberAsync(company, "Ada Admin", Cancellation);
        await Seed.CompanyGrantAsync(company, RoleIds.CompanyAdmin, administrator, Cancellation);
        issue = Ids.NewId();
        financeSession = await IssuedSessionAsync(finance, company);
        fin = Api.Billing(financeSession);
        admin = Api.Billing(await IssuedSessionAsync(administrator, company));
    }

    [Test]
    public async Task Should_ListTheProjectsCostsNewestFirst_When_SeveralAreRecorded()
    {
        await RecordAsync(project, new DateOnly(2026, 3, 1), "  A laptop ", 900);
        await RecordAsync(project, new DateOnly(2026, 4, 1), "A credit note", -50.5);
        await RecordAsync(otherProject, new DateOnly(2026, 4, 2), "Not this project's", 10);

        var listed = ApiClient.Deserialize<List<Expense>>(await ListAsync($"projectId={project:D}"));

        Assert.Multiple(() =>
        {
            Assert.That(listed.Select(expense => expense.Description), Is.EqualTo(new[] { "A credit note", "A laptop" }));
            Assert.That(listed.Select(expense => expense.Amount.Amount), Is.EqualTo(new[] { -50.5, 900.0 }));
            Assert.That(listed.Select(expense => expense.ProjectName), Is.All.EqualTo("Acme Storefront"));
            Assert.That(
                listed.Select(expense => DateOnly.FromDateTime(expense.IncurredOn.DateTime)),
                Is.EqualTo(new[] { new DateOnly(2026, 4, 1), new DateOnly(2026, 3, 1) }));
        });
    }

    [TestCase("from=2026-03-02", new[] { "April" })]
    [TestCase("to=2026-03-31", new[] { "March" })]
    [TestCase("from=2026-03-01&to=2026-04-01", new[] { "April", "March" })]
    [TestCase("from=&to=", new[] { "April", "March" })]
    public async Task Should_KeepOnlyTheWindow_When_TheListIsBounded(string window, string[] expected)
    {
        await RecordAsync(project, new DateOnly(2026, 3, 1), "March", 1);
        await RecordAsync(project, new DateOnly(2026, 4, 1), "April", 2);

        var listed = ApiClient.Deserialize<List<Expense>>(await ListAsync($"projectId={project:D}&{window}"));

        Assert.That(listed.Select(expense => expense.Description), Is.EqualTo(expected));
    }

    [Test]
    public async Task Should_ListNothing_When_TheProjectIsNotThisCompanys()
    {
        var response = await ListAsync($"projectId={Ids.NewId():D}");

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(response.Content, Is.EqualTo("[]"));
        });
    }

    [TestCase("")]
    [TestCase("projectId=acme")]
    [TestCase("projectId=00000000-0000-4000-8000-000000000001&from=15.06.2026")]
    public async Task Should_RefuseTheList_When_TheQueryCannotBeRead(string query) =>
        Assert.That((await ListAsync(query)).StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));

    [Test]
    public async Task Should_NameTheProject_When_AnExpenseIsRecordedAgainstOneThatIsNotThere()
    {
        var response = await fin.RecordExpenseRawAsync(
            BillingBodies.Expense(Ids.NewId(), WorkedDay, "Orphan", 5, "EUR"), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(ApiClient.FieldErrors(response, "projectId"), Is.EqualTo(new[] { "That project does not exist." }));
        });
    }

    [Test]
    public async Task Should_RemoveTheExpenseOnce_When_ItIsDeletedTwice()
    {
        var recorded = await RecordAsync(project, WorkedDay, "Once", 5);

        var first = await fin.DeleteExpenseRawAsync(recorded.Id, Cancellation);
        var second = await fin.DeleteExpenseRawAsync(recorded.Id, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
            Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        });
    }

    [Test]
    public async Task Should_LetFinanceCapTheProject_When_ItHoldsNoGrantOnIt()
    {
        var budget = await fin.SetBudgetAsync(project, BillingBodies.HoursBudget(8), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(budget.AmountHours, Is.EqualTo(8.0));
            Assert.That(budget.ProjectName, Is.EqualTo("Acme Storefront"));
        });
    }

    [Test]
    public async Task Should_DropTheCurrency_When_AMoneyBudgetIsReplacedByHours()
    {
        await admin.SetBudgetAsync(project, BillingBodies.MoneyBudget(4000, "EUR"), Cancellation);

        var replaced = await admin.SetBudgetAsync(project, BillingBodies.HoursBudget(8), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(replaced.Basis, Is.EqualTo(BudgetBasis.HOURS));
            Assert.That(replaced.AmountMoney, Is.Null);
            Assert.That(replaced.AmountHours, Is.EqualTo(8.0));
        });
    }

    [Test]
    public async Task Should_LeaveNoBudget_When_ItIsClearedTwice()
    {
        await admin.SetBudgetAsync(project, BillingBodies.HoursBudget(8), Cancellation);

        var first = await admin.ClearBudgetRawAsync(project, Cancellation);
        var second = await admin.ClearBudgetRawAsync(project, Cancellation);

        var listed = await admin.BudgetsAsync(Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
            Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
            Assert.That(listed, Is.Empty);
        });
    }

    [Test]
    public async Task Should_AnswerNotFound_When_TheProjectOfABudgetIsNotThere()
    {
        var set = await admin.SetBudgetRawAsync(Ids.NewId(), BillingBodies.HoursBudget(8), Cancellation);
        var cleared = await admin.ClearBudgetRawAsync(Ids.NewId(), Cancellation);
        var burnt = await admin.BurnRawAsync(Ids.NewId(), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(set.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(cleared.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(burnt.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        });
    }

    [Test]
    public async Task Should_ListOnlyThatClientsBudgets_When_TheListNamesAClient()
    {
        await admin.SetBudgetAsync(project, BillingBodies.HoursBudget(8), Cancellation);
        await admin.SetBudgetAsync(otherProject, BillingBodies.HoursBudget(16), Cancellation);

        var response = await SendAsync(new RestRequest($"/api/v1/budgets?clientId={globex:D}"));

        Assert.That(
            ApiClient.Deserialize<List<Budget>>(response).Select(budget => budget.ProjectKey),
            Is.EqualTo(new[] { "ENDG" }));
    }

    [Test]
    public async Task Should_RefuseTheList_When_TheClientFilterIsNotAnId() =>
        Assert.That(
            (await SendAsync(new RestRequest("/api/v1/budgets?clientId=globex"))).StatusCode,
            Is.EqualTo(HttpStatusCode.BadRequest));

    /// <summary>The price is in the card's currency and the ceiling in another: the figure is shown, the percentage is not.</summary>
    [Test]
    public async Task Should_ShowThePriceAndNoPercentage_When_TheCardAndTheBudgetAreInTwoCurrencies()
    {
        await admin.CreateRateCardAsync(BillingBodies.Card(acme, "CHF", BillingBodies.AllRoles(100.00)), Cancellation);
        await ApprovedHoursAsync(10.00m);

        var budget = await admin.SetBudgetAsync(project, BillingBodies.MoneyBudget(4000, "EUR"), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(budget.PricedToDate, Is.EqualTo(new Money(1000.00, "CHF")));
            Assert.That(budget.BurnPercent, Is.Null);
        });
    }

    /// <summary>The person's own rung, and only from the day it takes effect.</summary>
    [Test]
    public async Task Should_PriceAtThePersonsRate_When_ItsEntryWasEffectiveOnTheDayWorked()
    {
        await admin.CreateRateCardAsync(
            BillingBodies.Card(acme, "EUR", BillingBodies.AllRoles(100.00), BillingBodies.Person(worker, 140.00)), Cancellation);
        await ApprovedHoursAsync(10.00m);

        var budget = await admin.SetBudgetAsync(project, BillingBodies.MoneyBudget(4000, "EUR"), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(budget.PricedToDate, Is.EqualTo(new Money(1400.00, "EUR")));
            Assert.That(budget.BurnPercent, Is.EqualTo(35.0));
        });
    }

    [Test]
    public async Task Should_AnswerNotFound_When_ARateCardIsNotThere()
    {
        var read = await admin.RateCardRawAsync(Ids.NewId(), Cancellation);
        var updated = await admin.UpdateRateCardRawAsync(Ids.NewId(), BillingBodies.Card(acme, "EUR"), Cancellation);
        var deleted = await admin.DeleteRateCardRawAsync(Ids.NewId(), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(read.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(updated.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(deleted.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        });
    }

    [Test]
    public async Task Should_KeepTheStoredCard_When_AReplacementIsRefused()
    {
        var card = await admin.CreateRateCardAsync(
            BillingBodies.Card(acme, "EUR", BillingBodies.AllRoles(100.00)), Cancellation);

        var refused = await admin.UpdateRateCardRawAsync(
            card.Id, BillingBodies.Card(acme, "EUR", BillingBodies.AllRoles(-1)), Cancellation);

        var stored = await admin.RateCardAsync(card.Id, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(
                ApiClient.FieldErrors(refused, "entries"), Is.EqualTo(new[] { "Entry 1: an hourly rate cannot be negative." }));
            Assert.That(stored.Entries.Select(entry => entry.HourlyRate), Is.EqualTo(new[] { 100.0 }));
        });
    }

    [TestCase("POST", "/rate-cards", """{"currency":"EUR","entries":[{"scope":"TEAM"}]}""")]
    [TestCase("PUT", "/rate-cards/00000000-0000-4000-8000-000000000001", """{"currency":"EUR","entries":[{"scope":"TEAM"}]}""")]
    [TestCase("PUT", "/projects/00000000-0000-4000-8000-000000000001/budget", """{"basis":"DAYS","amount":1}""")]
    public async Task Should_RefuseTheBody_When_ItNamesAValueTheContractDoesNotList(string method, string path, string json)
    {
        var request = new RestRequest($"/api/v1{path}", Enum.Parse<Method>(method, ignoreCase: true))
            .AddStringBody(json, ContentType.Json);

        var response = await SendAsync(request);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
    }

    private Task<RestResponse> ListAsync(string query) => SendAsync(new RestRequest($"/api/v1/expenses?{query}"));

    private Task<RestResponse> SendAsync(RestRequest request) =>
        Api.ExecuteAsync(request.AddHeader("Authorization", $"Bearer {financeSession}"), Cancellation);

    private async Task<Expense> RecordAsync(Guid projectId, DateOnly on, string description, double amount)
    {
        var response = await fin.RecordExpenseRawAsync(
            BillingBodies.Expense(projectId, on, description, amount, "EUR"), Cancellation);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
        return ApiClient.Deserialize<Expense>(response);
    }

    private Task<Guid> ApprovedHoursAsync(decimal hours) =>
        Seed.PeriodWithIssueHoursAsync(
            company,
            new BillingPeriodRow(worker, new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 15), "APPROVED")
            {
                DecidedAt = new DateTimeOffset(2026, 6, 16, 9, 0, 0, TimeSpan.Zero),
                DecidedBy = administrator,
            },
            project,
            issue,
            WorkedDay,
            hours,
            Cancellation);
}

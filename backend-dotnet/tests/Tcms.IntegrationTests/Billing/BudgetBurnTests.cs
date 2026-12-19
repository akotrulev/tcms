using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Billing;

/// <summary>
/// Budget burn is a percentage, hours and not one money word (plan 032 Q2): the port of the Java
/// <c>com.tcms.billing.BudgetBurnTest</c>. It also drives the rate ladder over real grant rows.
/// </summary>
[TestFixture]
[Category("BothBackends")]
public sealed class BudgetBurnTests : BothBackendsTest
{
    private static readonly DateOnly WorkedDay = new(2026, 6, 15);

    private BillingClient dana = null!;
    private BillingClient fin = null!;
    private BillingClient admin = null!;
    private Guid company;
    private Guid moneyProject;
    private Guid hoursProject;
    private Guid internalProject;
    private Guid engineer;
    private Guid client;
    private Guid issue;
    private BillingPeriodRow approved = null!;

    [SetUp]
    public async Task SeedTheCompanyAsync()
    {
        company = await Seed.CompanyAsync(Cancellation);
        moneyProject = await Seed.TrackerProjectAsync(company, "BILM", "Acme Storefront", Cancellation);
        hoursProject = await Seed.TrackerProjectAsync(company, "BILH", "Acme Portal", Cancellation);
        internalProject = await Seed.TrackerProjectAsync(company, "BILI", "Internal Platform", Cancellation);
        engineer = await Seed.TrackerMemberAsync(company, "Dana Test", RoleIds.TestEngineer, [moneyProject, hoursProject], Cancellation);
        var finance = await Seed.TrackerMemberAsync(company, "Fin Ance", Cancellation);
        await Seed.CompanyGrantAsync(company, RoleIds.Finance, finance, Cancellation);
        var administrator = await Seed.TrackerMemberAsync(company, "Ada Admin", Cancellation);
        await Seed.CompanyGrantAsync(company, RoleIds.CompanyAdmin, administrator, Cancellation);
        client = await Seed.ClientAsync(company, "Acme Retail", "ACTIVE", Cancellation);
        issue = Ids.NewId();
        approved = new BillingPeriodRow(engineer, new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 15), "APPROVED")
        {
            DecidedAt = new DateTimeOffset(2026, 6, 16, 9, 0, 0, TimeSpan.Zero),
            DecidedBy = administrator,
        };
        dana = Api.Billing(await IssuedSessionAsync(engineer, company));
        fin = Api.Billing(await IssuedSessionAsync(finance, company));
        admin = Api.Billing(await IssuedSessionAsync(administrator, company));
    }

    [Test]
    public async Task Should_ServeNoMoneyWord_When_AnEngineerReadsAMoneyBudgetsBurn()
    {
        await admin.SetBudgetAsync(moneyProject, BillingBodies.MoneyBudget(40000.00, "EUR"), Cancellation);
        await Seed.PeriodWithIssueHoursAsync(company, approved, moneyProject, issue, WorkedDay, 10.00m, Cancellation);

        var response = await dana.BurnRawAsync(moneyProject, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var body = ApiClient.Body(response).ToLowerInvariant();
        Assert.Multiple(() =>
        {
            Assert.That(body, Does.Not.Contain("rate"));
            Assert.That(body, Does.Not.Contain("cost"));
            Assert.That(body, Does.Not.Contain("amount"));
            Assert.That(body, Does.Not.Contain("currency"));
            Assert.That(body, Does.Not.Contain("eur"));
            Assert.That(body, Does.Not.Contain("invoice"));
            Assert.That(body, Does.Not.Contain("40000"));
            Assert.That(body, Does.Contain("\"burnpercent\""));
        });
    }

    [Test]
    public async Task Should_AnswerAnUnknownPercentage_When_AMoneyBudgetsClientHasNoRateCard()
    {
        await admin.SetBudgetAsync(moneyProject, BillingBodies.MoneyBudget(40000.00, "EUR"), Cancellation);
        await Seed.AttachClientAsync(company, moneyProject, client, Cancellation);
        await Seed.PeriodWithIssueHoursAsync(company, approved, moneyProject, issue, WorkedDay, 10.00m, Cancellation);

        var burn = await dana.BurnAsync(moneyProject, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(burn.Basis, Is.EqualTo(BudgetBasis.MONEY));
            Assert.That(burn.BudgetHours, Is.Null);
            Assert.That(burn.ApprovedHours, Is.EqualTo(10.0));
            Assert.That(burn.BurnPercent, Is.Null);
        });
    }

    [Test]
    public async Task Should_PriceTheBurnThroughTheRoleRung_When_TheClientHasARateCard()
    {
        await Seed.AttachClientAsync(company, moneyProject, client, Cancellation);
        await admin.CreateRateCardAsync(
            BillingBodies.Card(client, "EUR", BillingBodies.Role(RoleIds.TestEngineer, 100.00)), Cancellation);
        await admin.SetBudgetAsync(moneyProject, BillingBodies.MoneyBudget(4000.00, "EUR"), Cancellation);
        await Seed.PeriodWithIssueHoursAsync(company, approved, moneyProject, issue, WorkedDay, 10.00m, Cancellation);

        var burn = await dana.BurnAsync(moneyProject, Cancellation);

        Assert.That(burn.BurnPercent, Is.EqualTo(25.0));
    }

    [Test]
    public async Task Should_ShowFinanceTheMoneyBehindTheBurn_When_TheBudgetsAreListed()
    {
        await Seed.AttachClientAsync(company, moneyProject, client, Cancellation);
        await admin.CreateRateCardAsync(
            BillingBodies.Card(client, "EUR", BillingBodies.Role(RoleIds.TestEngineer, 100.00)), Cancellation);
        await admin.SetBudgetAsync(moneyProject, BillingBodies.MoneyBudget(4000.00, "EUR"), Cancellation);
        await Seed.PeriodWithIssueHoursAsync(company, approved, moneyProject, issue, WorkedDay, 10.00m, Cancellation);

        var budgets = await fin.BudgetsAsync(Cancellation);

        var money = budgets.Single(row => row.ProjectId == moneyProject);
        Assert.Multiple(() =>
        {
            Assert.That(money.PricedToDate, Is.EqualTo(new Money(1000.00, "EUR")));
            Assert.That(money.AmountMoney, Is.EqualTo(new Money(4000.00, "EUR")));
            Assert.That(money.AmountHours, Is.Null);
            Assert.That(money.Client?.Name, Is.EqualTo("Acme Retail"));
        });
    }

    [Test]
    public async Task Should_NotClampTheBurnAtAHundred_When_AnHoursBudgetIsOverspent()
    {
        await admin.SetBudgetAsync(hoursProject, BillingBodies.HoursBudget(8.00), Cancellation);
        await Seed.PeriodWithIssueHoursAsync(company, approved, hoursProject, issue, WorkedDay, 10.00m, Cancellation);

        var burn = await dana.BurnAsync(hoursProject, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(burn.BudgetHours, Is.EqualTo(8.0));
            Assert.That(burn.BurnPercent, Is.EqualTo(125.0));
        });
    }

    [Test]
    public async Task Should_AnswerANullBasis_When_TheProjectHasNoBudget()
    {
        await Seed.PeriodWithIssueHoursAsync(company, approved, hoursProject, issue, WorkedDay, 10.00m, Cancellation);

        var burn = await dana.BurnAsync(hoursProject, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(burn.Basis, Is.Null);
            Assert.That(burn.BudgetHours, Is.Null);
            Assert.That(burn.BurnPercent, Is.Null);
            Assert.That(burn.ApprovedHours, Is.EqualTo(10.0));
        });
    }

    [Test]
    public async Task Should_CountApprovedIssueHoursAlone_When_PendingAndMeetingHoursExist()
    {
        await admin.SetBudgetAsync(hoursProject, BillingBodies.HoursBudget(100.00), Cancellation);
        var approvedPeriod = await Seed.PeriodWithIssueHoursAsync(
            company, approved, hoursProject, issue, WorkedDay, 10.00m, Cancellation);
        await Seed.PeriodWithIssueHoursAsync(
            company,
            new BillingPeriodRow(engineer, new DateOnly(2026, 6, 16), new DateOnly(2026, 6, 30), "SUBMITTED"),
            hoursProject,
            issue,
            new DateOnly(2026, 6, 20),
            7.00m,
            Cancellation);
        await Seed.NonIssueEntryAsync(
            company, new BillingEntryRow(approvedPeriod, engineer, WorkedDay, 4.00m), "MEETING", Cancellation);

        var burn = await dana.BurnAsync(hoursProject, Cancellation);

        Assert.That(burn.ApprovedHours, Is.EqualTo(10.0));
    }

    [Test]
    public async Task Should_ShowAnInternalProjectWithNoClient_When_ItHasABudget()
    {
        await admin.SetBudgetAsync(internalProject, BillingBodies.HoursBudget(200.00), Cancellation);

        var budgets = await fin.BudgetsAsync(Cancellation);

        var row = budgets.Single(budget => budget.ProjectId == internalProject);
        Assert.Multiple(() =>
        {
            Assert.That(row.Client, Is.Null);
            Assert.That(row.PricedToDate, Is.Null);
            Assert.That(row.AmountHours, Is.EqualTo(200.0));
            Assert.That(row.BurnPercent, Is.EqualTo(0.0));
        });
    }
}

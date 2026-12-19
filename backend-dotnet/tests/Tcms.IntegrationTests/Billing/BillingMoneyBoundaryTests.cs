using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Billing;

/// <summary>
/// Nobody outside Finance and the admins reaches the surface that knows a price (plan 032 Q2): the port of the Java
/// <c>com.tcms.billing.BillingMoneyBoundaryTest</c>. The refused operations are computed from the contract's <c>billing</c> tag, one
/// case each; <c>budget-burn</c> is the one a Test Engineer may call (019 D-h) and is asserted as that exception. The permissions the
/// Java evaluated are read from <c>GET /me/permissions</c>.
/// </summary>
[TestFixture]
[Category("BothBackends")]
public sealed class BillingMoneyBoundaryTests : BothBackendsTest
{
    private const string BudgetBurnOperation = "GET /projects/{projectId}/budget-burn";

    private static readonly DateOnly AugustStart = new(2026, 8, 1);
    private static readonly DateOnly AugustEnd = new(2026, 8, 31);

    private static readonly string[] MoneyKeys =
    [
        "billing:budget", "billing:expense", "billing:invoice", "billing:issue", "billing:read", "ratecard:manage", "ratecard:read",
    ];

    private BillingClient dana = null!;
    private BillingClient fin = null!;
    private BillingClient anna = null!;
    private BillingClient admin = null!;
    private CrmClient danaCrm = null!;
    private CrmClient finCrm = null!;
    private CrmClient annaCrm = null!;
    private BillingOperationRequests asEngineer = null!;
    private string danaToken = null!;
    private string annaToken = null!;
    private Guid project;
    private Guid client;

    [SetUp]
    public async Task SeedTheCompanyAsync()
    {
        var company = await Seed.CompanyAsync(Cancellation);
        project = await Seed.TrackerProjectAsync(company, "BND", "Acme Storefront", Cancellation);
        var administrator = await Seed.TrackerMemberAsync(company, "Ada Admin", Cancellation);
        await Seed.CompanyGrantAsync(company, RoleIds.CompanyAdmin, administrator, Cancellation);
        var finance = await Seed.TrackerMemberAsync(company, "Fin Ance", Cancellation);
        await Seed.CompanyGrantAsync(company, RoleIds.Finance, finance, Cancellation);
        var accountManager = await Seed.TrackerMemberAsync(company, "Anna Konto", Cancellation);
        await Seed.CompanyGrantAsync(company, RoleIds.AccountManager, accountManager, Cancellation);
        var engineer = await Seed.TrackerMemberAsync(company, "Dana Test", RoleIds.TestEngineer, [project], Cancellation);
        client = await Seed.ClientAsync(company, "Acme Retail", "ACTIVE", Cancellation);
        await Seed.AttachClientAsync(company, project, client, Cancellation);
        var issue = await Seed.TimeIssueFactAsync(company, project, new TimeIssueRow("BND-1", "Card capture"), Cancellation);
        await Seed.PeriodWithIssueHoursAsync(
            company,
            new BillingPeriodRow(engineer, AugustStart, AugustEnd, "APPROVED")
            {
                DecidedAt = new DateTimeOffset(2026, 8, 17, 9, 0, 0, TimeSpan.Zero),
                DecidedBy = administrator,
            },
            project,
            issue,
            new DateOnly(2026, 8, 12),
            10.00m,
            Cancellation);
        danaToken = await IssuedSessionAsync(engineer, company);
        annaToken = await IssuedSessionAsync(accountManager, company);
        var financeToken = await IssuedSessionAsync(finance, company);
        dana = Api.Billing(danaToken);
        anna = Api.Billing(annaToken);
        fin = Api.Billing(financeToken);
        admin = Api.Billing(await IssuedSessionAsync(administrator, company));
        danaCrm = Api.Crm(danaToken);
        annaCrm = Api.Crm(annaToken);
        finCrm = Api.Crm(financeToken);
        asEngineer = new BillingOperationRequests(dana, client, project, Ids);
    }

    private static async Task<IEnumerable<TestCaseData>> OperationsBehindAMoneyKey()
    {
        var declared = await ContractSchemas.OperationsTaggedAsync("billing", CancellationToken.None);
        return declared
            .Select(operation => $"{operation.Method} {operation.Path}")
            .Where(operation => operation != BudgetBurnOperation)
            .Select(operation => new TestCaseData(operation));
    }

    [Test]
    public async Task Should_SendARequestForEveryBillingOperation_When_TheContractsBillingTagIsRead()
    {
        var paths = await ContractSchemas.PathsTaggedAsync("billing", Cancellation);
        var declared = await ContractSchemas.OperationsTaggedAsync("billing", Cancellation);

        var summary = await asEngineer.SendAsync("GET /billing/summary", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(paths, Has.Count.GreaterThanOrEqualTo(11));
            Assert.That(asEngineer.Operations, Is.EquivalentTo(declared.Select(operation => $"{operation.Method} {operation.Path}")));
            Assert.That(summary.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), summary.Content);
        });
    }

    [TestCaseSource(nameof(OperationsBehindAMoneyKey))]
    public async Task Should_RefuseTheTestEngineer_When_TheOperationIsBehindAMoneyKey(string operation)
    {
        var response = await asEngineer.SendAsync(operation, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), $"{operation}: {response.Content}");
    }

    [Test]
    public async Task Should_ServeTheBurnToATestEngineer_When_TheProjectHasABudget()
    {
        await admin.SetBudgetAsync(project, BillingBodies.HoursBudget(100), Cancellation);

        var burn = await dana.BurnAsync(project, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(burn.BudgetHours, Is.EqualTo(100.0));
            Assert.That(burn.ApprovedHours, Is.EqualTo(10.0));
            Assert.That(burn.BurnPercent, Is.EqualTo(10.0));
        });
    }

    [Test]
    public async Task Should_HoldTimeLogAndNoMoneyKey_When_TheCallerIsATestEngineer()
    {
        var held = await Api.Me(danaToken).PermissionKeysAsync(project, Cancellation);

        var summary = await dana.SummaryRawAsync(null, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(held, Has.Member("time:log"));
            Assert.That(held.Intersect(MoneyKeys), Is.Empty);
            Assert.That(summary.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), summary.Content);
        });
    }

    [Test]
    public async Task Should_RefuseEveryMoneyScreen_When_TheCallerIsAnAccountManager()
    {
        var held = await Api.Me(annaToken).PermissionKeysAsync(project, Cancellation);

        var summary = await anna.SummaryRawAsync(null, Cancellation);
        var invoices = await anna.InvoicesRawAsync(null, Cancellation);
        var rateCards = await anna.RateCardsRawAsync(Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(held, Has.Member("client:read"));
            Assert.That(held.Intersect(MoneyKeys), Is.Empty);
            Assert.That(summary.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), summary.Content);
            Assert.That(invoices.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), invoices.Content);
            Assert.That(rateCards.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), rateCards.Content);
        });
    }

    [Test]
    public async Task Should_HideEveryAmount_When_AnAccountManagerReadsTheClientsBilling()
    {
        await admin.CreateRateCardAsync(BillingBodies.Card(client, "EUR", BillingBodies.AllRoles(78.00)), Cancellation);
        var drafted = await fin.DraftInvoiceAsync(BillingBodies.Draft(client, AugustStart, AugustEnd), Cancellation);
        await fin.IssueInvoiceAsync(drafted.Invoice.Id, Cancellation);
        var asFinance = await finCrm.BillingAsync(client, Cancellation);

        var response = await annaCrm.BillingRawAsync(client, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var asManager = ApiClient.Deserialize<ClientBillingSummary>(response);
        var body = ApiClient.Body(response).ToLowerInvariant();
        Assert.Multiple(() =>
        {
            Assert.That(asFinance.AmountsVisible, Is.True);
            Assert.That(asFinance.Rows, Has.Some.Matches<ClientBillingRow>(row => row.Amount is not null));
            Assert.That(asManager.AmountsVisible, Is.False);
            Assert.That(asManager.Rows, Is.Not.Empty.And.All.Matches<ClientBillingRow>(row => row.Amount is null));
            Assert.That(asManager.ApprovedHoursToDate, Is.EqualTo(asFinance.ApprovedHoursToDate));
            Assert.That(asManager.InvoiceCount, Is.EqualTo(asFinance.InvoiceCount));
            Assert.That(body, Does.Not.Contain("\"currency\""));
            Assert.That(body, Does.Not.Contain("rate"));
            Assert.That(body, Does.Not.Contain("cost"));
        });
    }

    [Test]
    public async Task Should_RefuseTheClientsBilling_When_TheCallerHoldsNoClientRead()
    {
        var held = await Api.Me(danaToken).PermissionKeysAsync(project, Cancellation);

        var response = await danaCrm.BillingRawAsync(client, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(held, Has.No.Member("client:read"));
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
        });
    }
}

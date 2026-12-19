using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Time;

/// <summary>
/// A Test Engineer logs hours and cannot see what they cost (plan 032 Q1): the port of the Java
/// <c>com.tcms.time.TimeMoneyBoundaryTest</c>. The permissions the Java evaluated are read from <c>GET /me/permissions</c>.
/// </summary>
[TestFixture]
[Category("BothBackends")]
public sealed class TimeMoneyBoundaryTests : BothBackendsTest
{
    private static readonly DateOnly Day = new(2026, 9, 7);
    private static readonly TimesheetDecisionInput Approve = new(TimesheetDecisionInputDecision.APPROVE, null);

    private static readonly string[] MoneyKeys =
    [
        "billing:budget", "billing:expense", "billing:invoice", "billing:issue", "billing:read", "ratecard:manage", "ratecard:read",
    ];

    private TimesheetClient dana = null!;
    private TimesheetClient leo = null!;
    private CrmClient anna = null!;
    private string danaToken = null!;
    private string leoToken = null!;
    private string annaToken = null!;
    private Guid project;

    [SetUp]
    public async Task SeedTheCompanyAsync()
    {
        var company = await Seed.CompanyAsync(Cancellation);
        project = await Seed.TrackerProjectAsync(company, "MNY", "Storefront", Cancellation);
        var engineer = await Seed.TrackerMemberAsync(company, "Dana Engineer", RoleIds.TestEngineer, [project], Cancellation);
        var lead = await Seed.TrackerMemberAsync(company, "Leo Lead", RoleIds.TestLead, [project], Cancellation);
        var accountManager = await Seed.TrackerMemberAsync(company, "Anna Konto", Cancellation);
        await Seed.CompanyGrantAsync(company, RoleIds.AccountManager, accountManager, Cancellation);
        await Seed.TimeIssueFactAsync(company, project, new TimeIssueRow("MNY-1", "Guest checkout") { EstimateHours = 16.00m }, Cancellation);
        danaToken = await IssuedSessionAsync(engineer, company);
        leoToken = await IssuedSessionAsync(lead, company);
        annaToken = await IssuedSessionAsync(accountManager, company);
        dana = Api.Timesheets(danaToken);
        leo = Api.Timesheets(leoToken);
        anna = Api.Crm(annaToken);
    }

    [Test]
    public async Task Should_HoldExactlyTheSevenMoneyKeys_When_TheCatalogueIsRead()
    {
        var catalogue = await CrmRows.PermissionKeysAsync(Cancellation, "billing", "ratecard");

        Assert.That(catalogue, Is.EqualTo(MoneyKeys));
        await dana.CurrentAsync(Day, Cancellation);
    }

    [Test]
    public async Task Should_HoldTimeLogAndNoMoneyKey_When_TheCallerIsATestEngineer()
    {
        var held = await Api.Me(danaToken).PermissionKeysAsync(project, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(held, Has.Member("time:log"));
            Assert.That(held.Intersect(MoneyKeys), Is.Empty);
        });
        await dana.CurrentAsync(Day, Cancellation);
    }

    [Test]
    public async Task Should_ServeNoMoneyWord_When_AnEngineerReadsTheirTimesheet()
    {
        await dana.LogAsync(TimeEntryBodies.Issue("MNY-1", Day, 4.0, "card form"), Cancellation);

        var response = await dana.CurrentRawAsync(Day, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var body = ApiClient.Body(response).ToLowerInvariant();
        Assert.Multiple(() =>
        {
            Assert.That(body, Does.Not.Contain("rate"));
            Assert.That(body, Does.Not.Contain("cost"));
            Assert.That(body, Does.Not.Contain("amount"));
            Assert.That(body, Does.Not.Contain("currency"));
            Assert.That(body, Does.Not.Contain("invoice"));
            Assert.That(body, Does.Not.Contain("budget"));
            Assert.That(ApiClient.Deserialize<TimesheetPeriod>(response).Entries.Select(entry => entry.Hours), Is.EqualTo(new[] { 4.0 }));
        });
    }

    [Test]
    public async Task Should_RefuseTheApprovalAndTheQueue_When_TheCallerIsATestLead()
    {
        var logged = await dana.LogAsync(TimeEntryBodies.Meeting(Day, 1.0), Cancellation);
        await dana.SubmitAsync(logged.PeriodId, Cancellation);

        var held = await Api.Me(leoToken).PermissionKeysAsync(project, Cancellation);
        var decision = await leo.DecideRawAsync(logged.PeriodId, Approve, Cancellation);
        var queue = await leo.QueueRawAsync(Day, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(held, Has.Member("time:log"));
            Assert.That(held, Has.No.Member("time:approve"));
            Assert.That(decision.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), decision.Content);
            Assert.That(queue.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), queue.Content);
        });
    }

    [Test]
    public async Task Should_ReadClientsAndHoldNoMoneyKey_When_TheCallerIsAnAccountManager()
    {
        var held = await Api.Me(annaToken).PermissionKeysAsync(project, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(held, Has.Member("client:read"));
            Assert.That(held.Intersect(MoneyKeys), Is.Empty);
            Assert.That(held, Has.No.Member("time:approve"));
            Assert.That(held, Has.No.Member("project:read"));
        });
        await anna.ListAsync(Cancellation);
    }
}

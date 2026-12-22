using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Operator;

/// <summary>
/// <c>seed-demo-data</c> end to end (plan 033 D17): the verb runs once, and every count is a literal of the Java's
/// <c>DemoSeedPlan</c>, <c>DemoContent</c> and seeders. The Java never had this test.
/// </summary>
/// <remarks>
/// <para>The two companies have fixed slugs, so the database must not hold them yet: a Java run starts from
/// <c>docker compose down -v</c>. The census is read right after the first run, so no later test changes what an earlier
/// one asserts. The setup stops only on an unknown verb: a first run that failed part-way still wrote rows, and each
/// fact is asserted on its own, with the run as evidence.</para>
/// <para>Non-parallelizable for the reason <c>OperatorVerbTest</c> gives: an in-process verb writes to the process console.</para>
/// </remarks>
[TestFixture]
[NonParallelizable]
public sealed class SeedDemoDataTests : ApiTest
{
    private const string Northwind = "northwind";
    private const string Vertex = "vertex";

    private readonly Dictionary<string, DemoCompanyCensus> census = new(StringComparer.Ordinal);
    private OperatorVerbRunner? runner;
    private VerbRun firstRun = null!;

    private OperatorVerbFlow Verbs => new(runner!);

    private static DemoSeedProbe Rows => new(Suite.SuperuserConnectionString);

    [OneTimeSetUp]
    public async Task SeedOnce()
    {
        Assert.That(await Rows.CompaniesAsync(Cancellation), Is.Empty,
            "the demo companies exist already: start the Java stack from `docker compose down -v`");
        runner = new OperatorVerbRunner(Suite.Postgres);
        firstRun = await Verbs.SeedDemoDataAsync([], Cancellation);
        Assert.That(firstRun.Stderr, Does.Not.Contain("Unknown verb"), firstRun.ToString());
        census[Northwind] = await Rows.CensusAsync(Northwind, Cancellation);
        census[Vertex] = await Rows.CensusAsync(Vertex, Cancellation);
    }

    [OneTimeTearDown]
    public void DisposeTheRunner() => runner?.Dispose();

    [Test]
    public void Should_ExitZeroWithNoRefusals_When_AnEmptyInstanceIsSeeded()
    {
        Assert.Multiple(() =>
        {
            Assert.That(firstRun.ExitCode, Is.EqualTo(0), firstRun.ToString());
            Assert.That(firstRun.Stdout, Does.Contain("Seeded demo data"), firstRun.ToString());
            Assert.That(firstRun.Stdout, Does.Not.Contain("Refusals — this fixture is INCOMPLETE").And.Not.Contain("was refused"), firstRun.ToString());
            Assert.That(firstRun.Stdout, Does.Contain("password: tcms-demo-2026"), firstRun.ToString());
        });
    }

    [Test]
    public async Task Should_CreateBothDemoCompanies_When_AnEmptyInstanceIsSeeded()
    {
        var companies = await Rows.CompaniesAsync(Cancellation);

        Assert.That(companies, Is.EqualTo(new[] { "northwind | Northwind Retail", "vertex | Vertex Health" }));
    }

    [Test]
    public async Task Should_SwitchAllFourModulesOn_When_TheDemoCompaniesAreSeeded()
    {
        var switches = await Rows.ModuleSwitchesAsync(Cancellation);

        Assert.That(switches, Is.EqualTo(new[] { "northwind,t,t,t,t", "vertex,t,t,t,t" }), firstRun.ToString());
    }

    [TestCase(Northwind, new[]
    {
        "admin@northwind.test", "engineer@northwind.test", "lead@northwind.test", "tester@northwind.test",
    })]
    [TestCase(Vertex, new[] { "admin@vertex.test", "lead@vertex.test", "member@vertex.test" })]
    public void Should_ActivateEveryPersonWithAPassword_When_ACompanyIsSeeded(string company, string[] people) =>
        Assert.That(census[company].People, Is.EqualTo(people), $"{company}: {firstRun}");

    [TestCase(Northwind, new[]
    {
        "admin@northwind.test | Company Admin | *",
        "engineer@northwind.test | Member | MOB",
        "engineer@northwind.test | Member | WEB",
        "lead@northwind.test | Manager | LEG",
        "lead@northwind.test | Manager | MOB",
        "lead@northwind.test | Manager | PAY",
        "lead@northwind.test | Manager | WEB",
        "tester@northwind.test | Member | *",
    })]
    [TestCase(Vertex, new[]
    {
        "admin@vertex.test | Company Admin | *",
        "lead@vertex.test | Manager | EHR",
        "member@vertex.test | Member | EHR",
    })]
    public void Should_GrantEachPersonTheirRole_When_ACompanyIsSeeded(string company, string[] grants) =>
        Assert.That(census[company].Grants, Is.EqualTo(grants), $"{company}: {firstRun}");

    [TestCase(Northwind, new[]
    {
        "LEG | Legacy Portal | archived",
        "MOB | Mobile Apps",
        "PAY | Payments Platform",
        "WEB | Storefront Web",
    })]
    [TestCase(Vertex, new[] { "EHR | Patient Records" })]
    public void Should_CreateTheProjects_When_ACompanyIsSeeded(string company, string[] projects) =>
        Assert.That(census[company].Projects, Is.EqualTo(projects), $"{company}: {firstRun}");

    [TestCase(Northwind, new[]
    {
        "LEG suites=0 cases=0",
        "MOB suites=2 cases=4",
        "PAY suites=0 cases=0",
        "WEB suites=4 cases=10",
    })]
    [TestCase(Vertex, new[] { "EHR suites=2 cases=3" })]
    public void Should_FillTheRepositoryToEachProjectsDepth_When_ACompanyIsSeeded(string company, string[] repository) =>
        Assert.That(census[company].SuitesAndCases, Is.EqualTo(repository), $"{company}: {firstRun}");

    [TestCase(Northwind, new[]
    {
        "MOB APPROVED=3", "MOB DRAFT=1", "WEB APPROVED=7", "WEB DRAFT=1", "WEB IN_REVIEW=2",
    })]
    [TestCase(Vertex, new[] { "EHR APPROVED=2", "EHR DRAFT=1" })]
    public void Should_SpreadTheCasesAcrossTheLifecycle_When_ACompanyIsSeeded(string company, string[] lifecycle) =>
        Assert.That(census[company].Lifecycle, Is.EqualTo(lifecycle), $"{company}: {firstRun}");

    [TestCase(Northwind, new[]
    {
        "MOB | Regression — 5.2.0 release candidate | COMPLETED | executions=4 results=4",
        "WEB | Accessibility sweep — not started | NOT_STARTED | executions=10 results=0",
        "WEB | CI — nightly automation | IN_PROGRESS | executions=7 results=7",
        "WEB | Regression — 2026.8.0 release candidate | COMPLETED | executions=10 results=10",
        "WEB | Smoke — nightly | IN_PROGRESS | executions=10 results=3",
    })]
    [TestCase(Vertex, new[] { "EHR | Regression — 3.1.4 release candidate | COMPLETED | executions=3 results=3" })]
    public void Should_CreateTheRunsAndTheirResults_When_ACompanyIsSeeded(string company, string[] runs) =>
        Assert.That(census[company].Runs, Is.EqualTo(runs), $"{company}: {firstRun}");

    [TestCase(Northwind, new[]
    {
        "MOB | 5.2.0 release test plan | DRAFT",
        "WEB | 2026.8.0 release test plan | APPROVED",
    })]
    [TestCase(Vertex, new[] { "EHR | 3.1.4 release test plan | DRAFT" })]
    public void Should_CreateATestPlanPerFilledProject_When_ACompanyIsSeeded(string company, string[] plans) =>
        Assert.That(census[company].Plans, Is.EqualTo(plans), $"{company}: {firstRun}");

    [TestCase(Northwind, new[]
    {
        "MOB | Entry and exit criteria | DRAFT",
        "MOB | Test approach | PUBLISHED",
        "WEB | Entry and exit criteria | DRAFT",
        "WEB | Environments — draft | DRAFT",
        "WEB | Test approach | PUBLISHED",
    })]
    [TestCase(Vertex, new[] { "EHR | Entry and exit criteria | DRAFT", "EHR | Test approach | PUBLISHED" })]
    public void Should_WriteTheDocumentationTree_When_ACompanyIsSeeded(string company, string[] pages) =>
        Assert.That(census[company].DocPages, Is.EqualTo(pages), $"{company}: {firstRun}");

    [TestCase(Northwind, new[]
    {
        "MOB | Triage the offline queue failures | To do | agent",
        "WEB | Automate the gift-card checkout case | Working | agent",
        "WEB | Move the nightly run to the new agent pool | Done",
        "WEB | Retire the duplicated smoke cases | To do",
        "WEB | Review the release test plan | In review | agent",
        "WEB | Rewrite the search filter cases after the facet change | Working",
        "WEB | Write the accessibility sweep charter | To do | agent",
    })]
    [TestCase(Vertex, new[] { "EHR | Triage the offline queue failures | To do | agent" })]
    public void Should_PlaceTheIssuesAcrossTheWorkflow_When_ACompanyIsSeeded(string company, string[] issues) =>
        Assert.That(census[company].Issues, Is.EqualTo(issues), $"{company}: {firstRun}");

    [TestCase(Northwind, new[]
    {
        "Quality Engineering | under - | members=3",
        "Storefront Squad | under Quality Engineering | members=2",
    })]
    [TestCase(Vertex, new[]
    {
        "Quality Engineering | under - | members=2",
        "Storefront Squad | under Quality Engineering | members=0",
    })]
    public void Should_BuildTheTeamTree_When_ACompanyIsSeeded(string company, string[] teams) =>
        Assert.That(census[company].Teams, Is.EqualTo(teams), $"{company}: {firstRun}");

    [TestCase(Northwind, new[]
    {
        "Acme Retail | projects=WEB | contacts=1 | card=EUR rungs=3",
        "Bergstrom Health | projects=MOB | contacts=1 | card=CHF rungs=1",
        "Kessler Clinic | projects=- | contacts=1 | card=-",
    })]
    [TestCase(Vertex, new[]
    {
        "Acme Retail | projects=EHR | contacts=1 | card=EUR rungs=3",
        "Bergstrom Health | projects=- | contacts=1 | card=-",
        "Kessler Clinic | projects=- | contacts=1 | card=-",
    })]
    public void Should_CreateTheClientsAndTheirRateCards_When_ACompanyIsSeeded(string company, string[] clients) =>
        Assert.That(census[company].Clients, Is.EqualTo(clients), $"{company}: {firstRun}");

    [TestCase(Northwind, new[]
    {
        "MOB budget HOURS 200.00",
        "MOB expense 1800.00 CHF",
        "WEB budget MONEY 40000.00 EUR",
        "WEB expense 640.00 EUR",
    })]
    [TestCase(Vertex, new[] { "EHR budget MONEY 40000.00 EUR", "EHR expense 640.00 EUR" })]
    public void Should_SetTheBudgetsAndRecordTheExpenses_When_ACompanyIsSeeded(string company, string[] money) =>
        Assert.That(census[company].BudgetsAndExpenses, Is.EqualTo(money), $"{company}: {firstRun}");

    [TestCase(Northwind, new[]
    {
        "Acme Retail | ISSUED | EUR | total=3150.00 | lines=2",
        "Bergstrom Health | DRAFT | CHF | total=- | lines=0",
    })]
    [TestCase(Vertex, new[] { "Acme Retail | ISSUED | EUR | total=3150.00 | lines=2" })]
    public void Should_IssueOneInvoiceAndDraftAnother_When_ACompanyIsSeeded(string company, string[] invoices) =>
        Assert.That(census[company].Invoices, Is.EqualTo(invoices), $"{company}: {firstRun}");

    [TestCase(Northwind, new[] { "APPROVED entries=5 hours=52.00", "SUBMITTED entries=1 hours=5.00" })]
    [TestCase(Vertex, new[] { "APPROVED entries=3 hours=38.00" })]
    public void Should_LogAndApproveTheHours_When_ACompanyIsSeeded(string company, string[] time) =>
        Assert.That(census[company].Time, Is.EqualTo(time), $"{company}: {firstRun}");

    [TestCase(Northwind, new[] { "person_profile=3", "skill=5", "allocation=4", "absence=1" })]
    [TestCase(Vertex, new[] { "person_profile=2", "skill=5", "allocation=2", "absence=1" })]
    public void Should_StaffTheProjects_When_ACompanyIsSeeded(string company, string[] staffing) =>
        Assert.That(census[company].Staffing, Is.EqualTo(staffing), $"{company}: {firstRun}");

    [TestCase(Northwind, new[]
    {
        "condition=3", "ai_proposal=1", "run_schedule=1", "ingestion_job=1", "evidence=3", "defect_link=3", "artifact=2",
        "report_job=1", "notification_channel=2", "api_token=2",
    })]
    [TestCase(Vertex, new[]
    {
        "condition=0", "ai_proposal=0", "run_schedule=0", "ingestion_job=0", "evidence=0", "defect_link=0", "artifact=0",
        "report_job=0", "notification_channel=0", "api_token=0",
    })]
    public void Should_FillTheRestOfTheFullProject_When_ACompanyIsSeeded(string company, string[] catalogue) =>
        Assert.That(census[company].Catalogue, Is.EqualTo(catalogue), $"{company}: {firstRun}");

    [Test]
    public async Task Should_AddNoRow_When_TheSeedIsRunAgain()
    {
        var before = await Rows.RowCountsAsync(Cancellation);

        var again = await Verbs.SeedDemoDataAsync([], Cancellation);

        var after = await Rows.RowCountsAsync(Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(again.ExitCode, Is.EqualTo(0), again.ToString());
            Assert.That(after, Is.EqualTo(before), again.ToString());
        });
    }

    [Test]
    public async Task Should_AddContentAndExitIncomplete_When_TheSeedIsForced()
    {
        var before = await Rows.CensusAsync(Northwind, Cancellation);

        var forced = await Verbs.SeedDemoDataAsync(["--force"], Cancellation);

        var after = await Rows.CensusAsync(Northwind, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(forced.ExitCode, Is.EqualTo(3), forced.ToString());
            Assert.That(forced.Stdout, Does.Contain("Refusals — this fixture is INCOMPLETE"), forced.ToString());
            Assert.That(before.Catalogue, Does.Contain("condition=3").And.Contain("run_schedule=1"), forced.ToString());
            Assert.That(after.Catalogue, Does.Contain("condition=6").And.Contain("run_schedule=2"), forced.ToString());
        });
    }

    [Test]
    public async Task Should_ExitTwoAndWriteNothing_When_AFlagIsUnknown()
    {
        var before = await Rows.RowCountsAsync(Cancellation);

        var refused = await Verbs.SeedDemoDataAsync(["--force", "--reset"], Cancellation);

        var after = await Rows.RowCountsAsync(Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(refused.ExitCode, Is.EqualTo(2), refused.ToString());
            Assert.That(refused.Stdout, Does.Contain("Unrecognised option(s): reset"), refused.ToString());
            Assert.That(refused.Stdout, Does.Contain("seed-demo-data [--force]"), refused.ToString());
            Assert.That(after, Is.EqualTo(before), refused.ToString());
        });
    }
}

using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Sorting;

/// <summary>
/// The base of Q1's tests: a <see cref="HandWorld"/> of its own for every test, on the run's host, where AI is off. Every issue is a
/// Task of Alpha filed through the API.
/// </summary>
public abstract class HandTest : ApiTest
{
    private HandWorld? world;

    protected HandWorld World => world ?? throw new InvalidOperationException("The world is not seeded; SeedTheWorld has not run.");

    [SetUp]
    public async Task SeedTheWorld()
    {
        var company = await Seed.TrackerCompanyAsync(Cancellation);
        var alpha = await Seed.TrackerProjectAsync(company, "ALP", "Alpha Payments", Cancellation);
        var beta = await Seed.TrackerProjectAsync(company, "BET", "Beta Mobile", Cancellation);
        var mara = await Seed.TrackerMemberAsync(company, "Mara Manager", RoleIds.Manager, [alpha, beta], Cancellation);
        var mila = await Seed.TrackerMemberAsync(company, "Mila Member", RoleIds.Member, [alpha], Cancellation);
        var zed = await Seed.TrackerMemberAsync(company, "Zed Nowhere", Cancellation);
        var ada = await Seed.TrackerMemberAsync(company, "Ada Admin", Cancellation);
        await Seed.CompanyGrantAsync(company, RoleIds.CompanyAdmin, ada, Cancellation);

        var milaSession = await IssuedSessionAsync(mila, company);
        var assistant = await Api.Assistants(milaSession).ConnectAsync(
            new AssistantInput("mila-bot", alpha), HttpStatusCode.Created, Cancellation);
        var ciSecret = SecretMint.ApiToken();
        await Seed.ProjectApiTokenAsync(company, mara, RoleIds.AutomationService, alpha, "hand-ci", ciSecret, Cancellation);

        var areaDimension = await ProjectRows.DimensionIdAsync(company, alpha, "area", Cancellation);
        var audienceDimension = await ProjectRows.DimensionIdAsync(company, alpha, "audience", Cancellation);
        var payments = await Seed.FeatureValueAsync(company, alpha, null, "Payments", "payments", null, 0, false, Cancellation);
        var checkout = await Seed.FeatureValueAsync(company, alpha, null, "Checkout", "checkout", null, 1, false, Cancellation);
        var cart = await Seed.FeatureValueAsync(company, alpha, null, "Cart", "cart", null, 2, true, Cancellation);
        var search = await Seed.FeatureValueAsync(company, beta, null, "Search", "search", null, 0, false, Cancellation);

        world = new HandWorld(
            company,
            alpha,
            beta,
            mara,
            mila,
            await IssuedSessionAsync(mara, company),
            milaSession,
            await IssuedSessionAsync(zed, company),
            await IssuedSessionAsync(ada, company),
            assistant.Secret,
            ciSecret.Secret,
            areaDimension,
            audienceDimension,
            payments,
            checkout,
            cart,
            search,
            await ProjectRows.ValueIdAsync(company, audienceDimension, "Internal", Cancellation),
            await ProjectRows.ValueIdAsync(company, audienceDimension, "Customer facing", Cancellation),
            await ProjectRows.ValueIdAsync(company, audienceDimension, "Operator facing", Cancellation),
            await Seed.StackRowAsync(company, alpha, "Web", 1, null, Cancellation),
            await Seed.StackRowAsync(company, alpha, "API", 2, null, Cancellation),
            await Api.Issues(milaSession).TypeIdAsync(alpha, "Task", Cancellation));
    }

    /// <summary>A create body for a Task of Alpha, for a test to add members to.</summary>
    protected CaseBody NewTask(string title = "Refunds fail for partial amounts") =>
        new CaseBody().With("projectId", World.Alpha).With("typeId", World.TaskType).With("title", title);

    protected Task<Issue> FileAsync(CaseBody? body = null, string? token = null) =>
        Api.Issues(token ?? World.MilaSession).CreateAsync(body ?? NewTask(), Cancellation);

    protected Task<Issue> ReadAsync(string key) => Api.Issues(World.MilaSession).GetAsync(key, Cancellation);

    /// <summary><c>PATCH</c> as <paramref name="token"/>, expecting <c>200</c>.</summary>
    protected Task<Issue> EditAsync(string token, string key, CaseBody body) => Api.Issues(token).UpdateAsync(key, body, Cancellation);

    /// <summary>Mila's assistant writes area Payments, audience Internal, stack Web and a summary: four suggested values.</summary>
    protected Task<Issue> SuggestAllFourAsync(string key) => EditAsync(
        World.MilaAssistant,
        key,
        new CaseBody()
            .With("areaId", World.Payments)
            .With("audienceId", World.Internal)
            .With("stackId", World.Web)
            .With("summary", "Refunds work for part of an order"));

    protected async Task<Issue> ConfirmAsync(string token, string key)
    {
        var response = await new HandSortingClient(Api, token).ConfirmRawAsync(key, Cancellation);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"confirm {key}: {response.Content}");
        return ApiClient.Deserialize<Issue>(response);
    }

    protected Task<string> MarksAsync(string key) => HandRows.MarksAsync(World.Company, key, Cancellation);

    /// <summary>Alpha's audit events of <paramref name="action"/>, read by the Manager. A test that asks files one issue.</summary>
    protected async Task<IReadOnlyList<AuditEvent>> HistoryAsync(string action)
    {
        var page = await Api.AuditEvents(World.MaraSession).ProjectTrailAsync(
            World.Alpha, new Harness.Clients.AuditTrailQuery(Size: 100, Action: action), Cancellation);
        return page.Items;
    }

    protected Task<Guid> SuiteAsync() =>
        Seed.SuiteAsync(World.Company, World.Alpha, new SuiteRow("ALP-TS-1", 1, "Root", "APPROVED"), Cancellation);

    /// <summary>One case of Alpha in <paramref name="suiteId"/> per entry of <paramref name="areas"/>, classified under it.</summary>
    protected async Task CasesInAreasAsync(Guid suiteId, params Guid[] areas)
    {
        foreach (var (area, index) in areas.Select((area, index) => (area, index)))
        {
            var number = index + 1;
            var id = await Seed.CaseAsync(
                World.Company, World.Alpha, new CaseRow($"ALP-TC-{number}", number, $"Case {number}") { SuiteId = suiteId }, Cancellation);
            await Seed.CaseClassifiedAsync(World.Company, id, area, Cancellation);
        }
    }

    /// <summary>A scratch database migrated to the script before <c>*__issue_sorting.sql</c>, whatever its number is by then (plan 040 D8).</summary>
    protected static async Task<ScratchDatabase> DatabaseBeforeSortingAsync()
    {
        var script = Directory.GetFiles(Tcms.Server.MigrateVerb.ScriptsDirectory, "V*__issue_sorting.sql").Single();
        var number = int.Parse(Path.GetFileName(script).Split("__")[0][1..], System.Globalization.CultureInfo.InvariantCulture);
        var database = await Suite.Postgres.CreateScratchDatabaseAsync($"tcms_q1_{Ids.NewId():N}", Cancellation);
        database.MigrateTo(number - 1, Cancellation);
        return database;
    }
}

using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Stacks;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Cut;

/// <summary>
/// The base of Q1's tests: plan 036's <c>StacksWorld</c>, fresh for every test, with the areas <c>Checkout</c>, <c>Payments</c> and
/// <c>Search</c> and two of the project's seeded audiences. Issues are filed through the API as the Manager and placed in a release by SQL,
/// so arranging a test depends on no operation under it.
/// </summary>
public abstract class CutTest : StacksTest
{
    private readonly Dictionary<string, Guid> types = [];

    protected Guid Checkout { get; private set; }

    protected Guid Payments { get; private set; }

    protected Guid Search { get; private set; }

    /// <summary>The first audience in list order, <c>Customer facing</c>: the cases' "Shoppers".</summary>
    protected Guid Customers { get; private set; }

    /// <summary>The second audience in list order, <c>Operator facing</c>: the cases' "Staff".</summary>
    protected Guid Operators { get; private set; }

    protected CutClient ManagerCuts => CutsAs(World.Manager);

    [SetUp]
    public async Task SeedTheAreasAsync()
    {
        types.Clear();
        Checkout = await AreaAsync("Checkout", "checkout", 0);
        Payments = await AreaAsync("Payments", "payments", 1);
        Search = await AreaAsync("Search", "search", 2);
        var audiences = await ProjectRows.DimensionIdAsync(World.Company, World.Project, "audience", Cancellation);
        Customers = await ProjectRows.ValueIdAsync(World.Company, audiences, "Customer facing", Cancellation);
        Operators = await ProjectRows.ValueIdAsync(World.Company, audiences, "Operator facing", Cancellation);
    }

    protected CutClient CutsAs(StackActor actor) => new(Api, actor.Token);

    protected async Task<string> FileAsync(
        string typeName, string title, Guid? area = null, Guid? audience = null, string? parentKey = null, string? summary = null)
    {
        var issues = Api.Issues(World.Manager.Token);
        if (!types.TryGetValue(typeName, out var type))
        {
            type = await issues.TypeIdAsync(World.Project, typeName, Cancellation);
            types[typeName] = type;
        }

        var body = IssueBodies.New(World.Project, type, title);
        if (area is not null)
        {
            body.With("areaId", area);
        }

        if (audience is not null)
        {
            body.With("audienceId", audience);
        }

        if (parentKey is not null)
        {
            body.With("parentKey", parentKey);
        }

        if (summary is not null)
        {
            body.With("summary", summary);
        }

        return (await issues.CreateAsync(body, Cancellation)).Key;
    }

    /// <summary>The issue's work is in <paramref name="of"/>'s release.</summary>
    protected Task InAsync(string key, StackIds of) => Flow.PlaceAsync(key, of.Stack, of.Release, TargetNow);

    /// <summary>The issue only targets <paramref name="of"/>'s release.</summary>
    protected Task TargetingAsync(string key, StackIds of) => Flow.PlaceAsync(key, of.Stack, of.Release, null);

    /// <summary>A Task that is in <paramref name="of"/>'s release.</summary>
    protected async Task<string> TaskInAsync(StackIds of, string title, Guid? area = null, Guid? audience = null)
    {
        var key = await FileAsync("Task", title, area, audience);
        await InAsync(key, of);
        return key;
    }

    /// <summary><paramref name="count"/> Tasks in <paramref name="of"/>'s release, their numbers ascending.</summary>
    protected async Task<IReadOnlyList<string>> TasksInAsync(StackIds of, int count, Guid? area, Guid? audience)
    {
        var keys = new List<string>();
        for (var number = 1; number <= count; number++)
        {
            keys.Add(await TaskInAsync(of, $"Card {number} of {count}", area, audience));
        }

        return keys;
    }

    protected Task DoneAsync(string key) => Seed.PutIssueInStatusAsync(World.Company, World.Project, key, "Done", Cancellation);

    protected async Task<CutShop> ShopAsync()
    {
        var backend = await Flow.StackAsync("Backend", "2.4.0");
        var one = await FileAsync("Story", "Card SHP-1", Checkout, Customers, summary: "Pay with a saved card");
        var two = await FileAsync("Sub-task", "Card SHP-2", parentKey: one);
        var three = await FileAsync("Sub-task", "Card SHP-3", parentKey: one);
        var four = await FileAsync("Bug", "Card SHP-4", Checkout, Customers);
        var five = await FileAsync("Task", "Card SHP-5", Payments, Customers);
        var six = await FileAsync("Task", "Card SHP-6", Payments, Operators, summary: "Refunds show the card used");
        var seven = await FileAsync("Task", "Card SHP-7", Checkout);
        var eight = await FileAsync("Task", "Card SHP-8", audience: Customers);
        var nine = await FileAsync("Task", "Card SHP-9");
        var ten = await FileAsync("Task", "Card SHP-10", Checkout, Customers);
        var eleven = await FileAsync("Task", "Card SHP-11", Payments, Operators);
        var shop = new CutShop(backend, [one, two, three, four, five, six, seven, eight, nine, ten, eleven]);
        foreach (var key in shop.Of(1, 2, 3, 4, 5, 6, 7, 8, 9))
        {
            await InAsync(key, backend);
        }

        foreach (var key in shop.Of(10, 11))
        {
            await TargetingAsync(key, backend);
        }

        return shop;
    }

    /// <summary>The Manager cuts exactly what a preview taken now shows.</summary>
    protected async Task<CutResult> CutAsync(
        Guid releaseId, IReadOnlyList<string>? holdBack = null, string? nextVersion = null, string? nextTargetDate = null)
    {
        var preview = await ManagerCuts.PreviewAsync(releaseId, Cancellation);
        var body = CutBodies.Of(Keys(preview.Contents), holdBack ?? [], nextVersion, nextTargetDate);
        return await ManagerCuts.CutAsync(releaseId, body, Cancellation);
    }

    protected Task<ReleaseContents> ContentsAsync(Guid releaseId) => ManagerCuts.ContentsAsync(releaseId, Cancellation);

    protected Task<IReadOnlyList<string>> ReleaseLinesAsync() =>
        StackRows.ReleaseLinesAsync(World.Company, World.Project, Cancellation);

    protected Task<IssuePlacement> PlacementAsync(string key) => StackRows.PlacementAsync(World.Company, key, Cancellation);

    /// <summary>One statement as <c>tcms_owner</c> with the company set, for the state no operation can stage.</summary>
    protected async Task SqlAsync(string sql, params (string Name, object? Value)[] parameters)
    {
        await using var transaction = await CompanyTransaction.BeginAsync(Suite.OwnerConnectionString, World.Company, Cancellation);
        await transaction.ExecuteAsync(sql, Cancellation, parameters);
        await transaction.CommitAsync(Cancellation);
    }

    protected static string[] Keys(ReleaseContents contents) => contents.Issues.Select(issue => issue.Key).ToArray();

    protected static ReleaseIssue Row(ReleaseContents contents, string key) => contents.Issues.Single(issue => issue.Key == key);

    /// <summary>The keys of one part of one area; a null <paramref name="area"/> is "No area".</summary>
    protected static string[] KeysIn(ReleaseContents contents, Guid? area, int part) =>
        contents.Issues.Where(issue => issue.AreaId == area && issue.Part == part).Select(issue => issue.Key).ToArray();

    /// <summary>How many issues each part of <paramref name="area"/> holds, in part order.</summary>
    protected static int[] PartSizes(ReleaseContents contents, Guid? area) =>
        contents.Issues.Where(issue => issue.AreaId == area).GroupBy(issue => issue.Part).OrderBy(part => part.Key)
            .Select(part => part.Count()).ToArray();

    protected static void AssertProblem(RestResponse response, HttpStatusCode status, string type)
    {
        Assert.That(response.StatusCode, Is.EqualTo(status), response.Content);
        Assert.That(ApiClient.Deserialize<Problem>(response).Type, Is.EqualTo(type), response.Content);
    }

    private Task<Guid> AreaAsync(string name, string path, int position) =>
        Seed.FeatureValueAsync(World.Company, World.Project, null, name, path, null, position, false, Cancellation);
}

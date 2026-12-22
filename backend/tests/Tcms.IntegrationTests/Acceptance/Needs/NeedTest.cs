using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Cut;
using Tcms.IntegrationTests.Acceptance.Sorting;
using Tcms.IntegrationTests.Acceptance.Stacks;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Needs;

/// <summary>
/// The base of Q1's tests: plan 036's <c>StacksWorld</c>, fresh for every test, in whose project <c>STK</c> the test cases' data sets
/// are filed. Issues are filed through the API as the Manager and placed by SQL, so arranging a test depends on no operation under it.
/// </summary>
public abstract class NeedTest : StacksTest
{
    private readonly Dictionary<(Guid Project, string Type), Guid> types = [];

    [SetUp]
    public void ForgetTheTypes() => types.Clear();

    protected NeedClient NeedsAs(StackActor actor) => new(Api, actor.Token);

    protected CutClient ManagerCuts => new(Api, World.Manager.Token);

    /// <summary>The Member adds "<paramref name="needing"/> needs <paramref name="needed"/>", expecting <c>200</c>.</summary>
    protected Task<Issue> NeedAsync(string needing, string needed) => NeedsAs(World.Member).AddAsync(needing, needed, Cancellation);

    protected Task<Issue> ReadAsync(string key) => Api.Issues(World.Member.Token).GetAsync(key, Cancellation);

    /// <summary>An issue of <paramref name="typeName"/> in <paramref name="projectId"/>, filed through the API as <paramref name="actor"/>.</summary>
    protected async Task<string> FileAsync(StackActor actor, Guid projectId, string typeName, string title, string? parentKey = null)
    {
        var issues = Api.Issues(actor.Token);
        var body = IssueBodies.New(projectId, await TypeAsync(actor, projectId, typeName), title);
        return (await issues.CreateAsync(parentKey is null ? body : body.With("parentKey", parentKey), Cancellation)).Key;
    }

    protected Task<string> FileAsync(string typeName, string title, string? parentKey = null) =>
        FileAsync(World.Manager, World.Project, typeName, title, parentKey);

    /// <summary>The issue's work is in <paramref name="of"/>'s release.</summary>
    protected Task InAsync(string key, StackIds of) => Flow.PlaceAsync(key, of.Stack, of.Release, TargetNow);

    /// <summary>The issue carries <paramref name="stack"/> and is in no release.</summary>
    protected Task StackOnlyAsync(string key, Guid stack) => Seed.PlaceIssueRowAsync(World.Company, key, stack, null, null, Cancellation);

    protected Task StatusAsync(string key, string status) =>
        Seed.PutIssueInStatusAsync(World.Company, World.Project, key, status, Cancellation);

    protected async Task<NeedShop> ShopAsync()
    {
        var backend = await Flow.StackAsync("Backend", "2.5.0");
        var frontend = await Flow.StackAsync("Frontend", "3.1.0");
        var mobile = await Flow.StackAsync("Mobile", "1.4.0");
        var one = await FileAsync("Task", "API: order history");
        var two = await FileAsync("Task", "API: refunds");
        var three = await FileAsync("Story", "Web: order history page");
        var four = await FileAsync("Sub-task", "Web: history list", three);
        var five = await FileAsync("Task", "Web: refund button");
        var six = await FileAsync("Task", "App: order history");
        var seven = await FileAsync("Task", "API: export");
        var eight = await FileAsync("Task", "Web: export button");
        var nine = await FileAsync("Epic", "Orders");
        var ten = await FileAsync("Task", "Release note");
        var eleven = await FileAsync("Task", "App: icons");
        var shop = new NeedShop(backend, frontend, mobile, [one, two, three, four, five, six, seven, eight, nine, ten, eleven]);
        foreach (var key in shop.Of(1, 2))
        {
            await InAsync(key, backend);
        }

        foreach (var key in shop.Of(3, 4, 5, 8))
        {
            await InAsync(key, frontend);
        }

        foreach (var key in shop.Of(6, 11))
        {
            await InAsync(key, mobile);
        }

        await StackOnlyAsync(shop[7], backend.Stack);

        // A new issue is listed only on the refinement board; "To do" puts every card these tests read on the building board too.
        foreach (var key in shop.Of(1, 2, 3, 4, 5, 6, 7, 8, 10, 11))
        {
            await StatusAsync(key, "To do");
        }

        return shop;
    }

    protected async Task<NeedStages> StagesAsync()
    {
        var backend = await Flow.StackAsync("Backend", "2.5.0");
        var frontend = await Flow.StackAsync("Frontend", "3.1.0");
        var backendCut = await Seed.CutReleaseRowAsync(
            World.Company, World.Project, backend.Stack, "2.4.0", TargetNow.AddDays(-1), Cancellation);
        var backendClosed = await Seed.ClosedReleaseRowAsync(
            World.Company, World.Project, backend.Stack, "2.3.0", TargetNow.AddDays(-9), TargetNow.AddDays(-8), Cancellation);
        var frontendCut = await Seed.CutReleaseRowAsync(
            World.Company, World.Project, frontend.Stack, "3.0.0", TargetNow.AddDays(-1), Cancellation);
        var frontendClosed = await Seed.ClosedReleaseRowAsync(
            World.Company, World.Project, frontend.Stack, "2.9.0", TargetNow.AddDays(-9), TargetNow.AddDays(-8), Cancellation);
        var needed = await OneInEachStageAsync(
            "Needed", backend.Stack, [null, backend.Release, backendCut, backendClosed]);
        var needing = await OneInEachStageAsync(
            "Needing", frontend.Stack, [null, frontend.Release, frontendCut, frontendClosed]);
        return new NeedStages(backend, frontend, backendCut, backendClosed, needed, needing);
    }

    /// <summary>Every needing task needs every needed task: the sixteen stage pairs at once.</summary>
    protected async Task NeedEveryPairAsync(NeedStages stages)
    {
        foreach (var needing in stages.Needing)
        {
            foreach (var needed in stages.Needed)
            {
                await NeedAsync(needing, needed);
            }
        }
    }

    /// <summary>The issue's card, from whichever of the project's boards lists it.</summary>
    protected async Task<BoardIssueCard> CardAsync(string key)
    {
        var boards = Api.Boards(World.Member.Token);
        var cards = new List<BoardIssueCard>();
        foreach (var board in await boards.ListAsync(World.Project, Cancellation))
        {
            var contents = await boards.CardsAsync(board.Id, Cancellation);
            cards.AddRange(contents.Lanes.SelectMany(lane => lane.Cards).Where(card => card.Key == key));
        }

        Assert.That(cards, Is.Not.Empty, $"No board of the project lists {key}.");
        return cards[0];
    }

    /// <summary>The <c>issue.need_*</c> entries of the issue's history.</summary>
    protected async Task<IReadOnlyList<(string Action, Guid? By)>> NeedHistoryAsync(string key)
    {
        var rows = await new ApplyProbe(Suite.SuperuserConnectionString, World.Company).HistoryAsync(key, Cancellation);
        return rows
            .Where(row => row.Action.StartsWith("issue.need_", StringComparison.Ordinal))
            .Select(row => (row.Action, row.ActorUserId))
            .ToList();
    }

    /// <summary>One statement as <c>tcms_owner</c> with the company set, for the state no operation can stage.</summary>
    protected async Task SqlAsync(string sql, params (string Name, object? Value)[] parameters)
    {
        await using var transaction = await CompanyTransaction.BeginAsync(Suite.OwnerConnectionString, World.Company, Cancellation);
        await transaction.ExecuteAsync(sql, Cancellation, parameters);
        await transaction.CommitAsync(Cancellation);
    }

    /// <summary>The Manager cuts exactly what a preview taken now shows, holding nothing back.</summary>
    protected async Task<CutResult> CutAsync(Guid releaseId)
    {
        var preview = await ManagerCuts.PreviewAsync(releaseId, Cancellation);
        var seen = preview.Contents.Issues.Select(issue => issue.Key).ToArray();
        return await ManagerCuts.CutAsync(releaseId, CutBodies.Of(seen, [], null, null), Cancellation);
    }

    protected static string[]? KeysOf(IEnumerable<NeedLink>? links) => links?.Select(link => link.Key).ToArray();

    protected static (string Key, bool Behind)[]? MarksOf(IEnumerable<NeedLink>? links) =>
        links?.Select(link => (link.Key, link.Behind)).ToArray();

    protected static (string Key, bool Behind)[] MarksOf(IEnumerable<CardNeed> needs) =>
        needs.Select(need => (need.Key, need.Behind)).ToArray();

    protected static void AssertProblem(RestResponse response, HttpStatusCode status, string type)
    {
        Assert.That(response.StatusCode, Is.EqualTo(status), response.Content);
        Assert.That(ApiClient.Deserialize<Problem>(response).Type, Is.EqualTo(type), response.Content);
    }

    private async Task<Guid> TypeAsync(StackActor actor, Guid projectId, string typeName)
    {
        if (!types.TryGetValue((projectId, typeName), out var type))
        {
            type = await Api.Issues(actor.Token).TypeIdAsync(projectId, typeName, Cancellation);
            types[(projectId, typeName)] = type;
        }

        return type;
    }

    /// <summary>One task of <paramref name="stack"/> per release, in order; a null release leaves its task with the stack alone.</summary>
    private async Task<IReadOnlyList<string>> OneInEachStageAsync(string label, Guid stack, IReadOnlyList<Guid?> releases)
    {
        var keys = new List<string>();
        foreach (var release in releases)
        {
            var key = await FileAsync("Task", $"{label} {keys.Count}");
            await Seed.PlaceIssueRowAsync(
                World.Company, key, stack, release, release is null ? null : TargetNow, Cancellation);
            await StatusAsync(key, "To do");
            keys.Add(key);
        }

        return keys;
    }

    /// <summary>The project's epic type, for the one change no operation can make: turning an issue into an epic.</summary>
    protected Task<Guid> EpicTypeAsync() => TypeAsync(World.Manager, World.Project, "Epic");
}

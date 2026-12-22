using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Stacks;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Cut;

/// <summary>
/// The base of the owner and part tests: plan 036's <c>StacksWorld</c>, fresh for every test, with the areas <c>Checkout</c> and
/// <c>Payments</c>. Issues are filed through the API as the Manager and placed in the release by SQL, so arranging a test depends on no
/// operation under it.
/// </summary>
public abstract class AreaTest : StacksTest
{
    private readonly Dictionary<string, Guid> types = [];

    protected Guid Checkout { get; private set; }

    protected Guid Payments { get; private set; }

    protected AreaClient ManagerAreas => AreasAs(World.Manager);

    protected AreaClient MemberAreas => AreasAs(World.Member);

    [SetUp]
    public async Task SeedTheAreasAsync()
    {
        types.Clear();
        Checkout = await AreaAsync("Checkout", "checkout", 0);
        Payments = await AreaAsync("Payments", "payments", 1);
    }

    protected AreaClient AreasAs(StackActor actor)
    {
        ArgumentNullException.ThrowIfNull(actor);
        return new AreaClient(Api, actor.Token);
    }

    protected async Task<AreaShop> ShopAsync()
    {
        var backend = await Flow.StackAsync("Backend", "2.4.0");
        var checkout = await InAsync(backend, "Task", "Card form", Checkout);
        var payments = await InAsync(backend, "Task", "Refund screen", Payments);
        return new AreaShop(backend, checkout, payments);
    }

    protected async Task<AreaPartsShop> PartsShopAsync()
    {
        var backend = await Flow.StackAsync("Backend", "2.4.0");
        var checkout = new List<string>();
        for (var number = 1; number <= 12; number++)
        {
            checkout.Add(await InAsync(backend, "Task", $"Card {number} of 12", Checkout));
        }

        var story = await InAsync(backend, "Story", "Pay with a saved card", Payments);
        var subtask = await InAsync(backend, "Sub-task", "Store the card", null, story);
        var targeting = await FileAsync("Task", "Card saved for later", Checkout, null);
        await Flow.PlaceAsync(targeting, backend.Stack, backend.Release, null);
        return new AreaPartsShop(backend, checkout, subtask, targeting);
    }

    /// <summary>The release area of that area and part; the test fails where the contents hold none or two.</summary>
    protected static ReleaseArea AreaOf(ReleaseContents contents, Guid areaId, int part) =>
        contents.ReleaseAreas.Single(area => area.AreaId == areaId && area.Part == part);

    /// <summary>The parts the release holds a release area for, in the area, ascending.</summary>
    protected static int[] PartsOf(ReleaseContents contents, Guid areaId) =>
        contents.ReleaseAreas.Where(area => area.AreaId == areaId).Select(area => area.Part).Order().ToArray();

    /// <summary>How many issues each part of the area holds, in part order.</summary>
    protected static int[] PartSizes(ReleaseContents contents, Guid areaId) =>
        contents.Issues.Where(issue => issue.AreaId == areaId).GroupBy(issue => issue.Part).OrderBy(part => part.Key)
            .Select(part => part.Count()).ToArray();

    private async Task<string> InAsync(StackIds of, string typeName, string title, Guid? area, string? parentKey = null)
    {
        var key = await FileAsync(typeName, title, area, parentKey);
        await Flow.PlaceAsync(key, of.Stack, of.Release, TargetNow);
        return key;
    }

    private async Task<string> FileAsync(string typeName, string title, Guid? area, string? parentKey)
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

        if (parentKey is not null)
        {
            body.With("parentKey", parentKey);
        }

        return (await issues.CreateAsync(body, Cancellation)).Key;
    }

    private Task<Guid> AreaAsync(string name, string path, int position) =>
        Seed.FeatureValueAsync(World.Company, World.Project, null, name, path, null, position, false, Cancellation);
}

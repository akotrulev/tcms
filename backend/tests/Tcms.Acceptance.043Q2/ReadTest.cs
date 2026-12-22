using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Cut;
using Tcms.IntegrationTests.Acceptance.Stacks;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Acceptance.Testing;

/// <summary>
/// The base of Q2's tests: plan 041's <c>CutTest</c> with an <c>Accounts</c> area. The release is cut through
/// <c>cutRelease</c> and every verdict is recorded through its operation.
/// </summary>
public abstract class ReadTest : CutTest
{
    protected Guid Accounts { get; private set; }

    protected IssueClient MemberIssues => Api.Issues(World.Member.Token);

    protected ReleaseClient MemberReleases => Api.Releases(World.Member.Token);

    protected AreaClient MemberAreas => new(Api, World.Member.Token);

    [SetUp]
    public async Task SeedTheAccountsAreaAsync() =>
        Accounts = await Seed.FeatureValueAsync(
            World.Company, World.Project, null, "Accounts", "accounts", null, 3, false, Cancellation);

    protected async Task<ReadShop> ReadShopAsync()
    {
        var backend = await Flow.StackAsync("Backend", "2.4.0");
        var one = await FileAsync("Task", "API: refunds", Payments, Customers);
        var two = await FileAsync("Task", "API: receipts", Payments, Customers);
        var three = await FileAsync("Task", "Staff refund list", Payments, Operators);
        var four = await FileAsync("Task", "API: password reset", Accounts, Customers);
        var five = await FileAsync("Story", "Order history", Accounts, Customers);
        var six = await FileAsync("Sub-task", "History query", parentKey: five);
        var seven = await FileAsync("Sub-task", "History export", parentKey: five);
        var eight = await FileAsync("Task", "Nightly cleanup");
        var nine = await FileAsync("Task", "Lock after five tries", Accounts, Operators);
        var ten = await FileAsync("Task", "Session timeout", Accounts, Operators);
        string[] keys = [one, two, three, four, five, six, seven, eight, nine, ten];
        foreach (var key in keys)
        {
            await InAsync(key, backend);
            await DoneAsync(key);
        }

        var cut = await CutAsync(backend.Release);
        return new ReadShop(backend, cut.Next.Id, keys);
    }

    protected ReadVerdictFlow VerdictsOn(Guid releaseId) => VerdictsOn(releaseId, World.Member);

    protected ReadVerdictFlow VerdictsOn(Guid releaseId, StackActor tester) =>
        new(new ReadVerdictClient(Api, tester.Token), CutsAs(tester), releaseId, Cancellation);

    /// <summary>
    /// The harness clock stands still, so what a check of <paramref name="key"/> and the issue's status already carry is moved
    /// one minute into the past; the next write is then later than both (test plan §8).
    /// </summary>
    protected async Task LetAMinutePassAsync(string key)
    {
        await SqlAsync(
            """
            UPDATE release_check SET created_at = created_at - interval '1 minute', moved_at = moved_at - interval '1 minute'
             WHERE issue_id = (SELECT id FROM issue WHERE issue_key = @key)
            """,
            ("key", key));
        await SqlAsync(
            "UPDATE issue SET status_entered_at = status_entered_at - interval '1 minute' WHERE issue_key = @key", ("key", key));
    }

    /// <summary>The Member moves the issue by hand, along the project's workflow.</summary>
    protected async Task MoveAsync(string key, string statusName)
    {
        var issue = await MemberIssues.GetAsync(key, Cancellation);
        var target = issue.AllowedTransitions.Single(status => status.Name == statusName).Id;
        await MemberIssues.TransitionAsync(key, target, Cancellation);
    }

    protected Task RemoveTheMoveAsync(string fromStatus, string toStatus) =>
        SqlAsync(
            """
            DELETE FROM issue_transition
             WHERE from_status_id = (SELECT id FROM issue_status WHERE project_id = @project AND name = @from)
               AND to_status_id = (SELECT id FROM issue_status WHERE project_id = @project AND name = @to)
            """,
            ("project", World.Project),
            ("from", fromStatus),
            ("to", toStatus));

    /// <summary>A closed release by SQL: <c>closeRelease</c> does not exist when these tests first run.</summary>
    protected Task CloseBySqlAsync(Guid releaseId) =>
        SqlAsync(
            "UPDATE release SET status = 'CLOSED', closed_at = @at WHERE id = @release",
            ("at", TargetNow.ToUniversalTime()),
            ("release", releaseId));

    protected Task MarkMustTestAsync(string key) =>
        MemberIssues.UpdateAsync(key, new CaseBody().With("mustTest", true), Cancellation);

    protected Task StartTestingAsync(Guid releaseId, Guid area) =>
        MemberAreas.SetAreaAsync(releaseId, AreaBodies.Area(area, 1, null, null).With("started", true), Cancellation);

    /// <summary>The states of part 1 of <c>Payments</c>, <c>Accounts</c> and "No area", as the contents read now.</summary>
    protected async Task<(AreaTestState Payments, AreaTestState Accounts, AreaTestState NoArea)> ReadAreasAsync(Guid releaseId)
    {
        var contents = await ContentsAsync(releaseId);
        return (StateOf(contents, Payments), StateOf(contents, Accounts), StateOf(contents, null));
    }

    protected static AreaTestState StateOf(ReleaseContents contents, Guid? area, int part = 1) =>
        contents.ReleaseAreas.Single(each => each.AreaId == area && each.Part == part).TestState;

    protected static (string Key, IssueTestState State, Guid? Area, Guid? Audience)[] RowsOf(
        ReleaseContents contents, params string[] keys) =>
        keys.Select(key => Row(contents, key))
            .Select(row => (row.Key, row.TestState, row.AreaId, row.AudienceId))
            .ToArray();

    /// <summary>The <c>failedIn</c> of every card the project's building board shows for the issue: none when it lists none.</summary>
    protected async Task<IReadOnlyList<FailedIn?>> ReadMarksAsync(string key)
    {
        var boards = Api.Boards(World.Member.Token);
        var building = (await boards.ListAsync(World.Project, Cancellation)).Single(board => board.Kind == BoardKind.BUILDING);
        var contents = await boards.CardsAsync(building.Id, Cancellation);
        return contents.Lanes.SelectMany(lane => lane.Cards).Where(card => card.Key == key).Select(card => card.FailedIn).ToList();
    }

    /// <summary><c>failedVerdict</c> as the Member's assistant, who works the issue, is told it.</summary>
    protected async Task<TestVerdict?> ReadFailedVerdictAsync(string key) =>
        (await Api.Issues(World.MemberAssistant.Token).AgentContextAsync(key, Cancellation)).FailedVerdict;
}

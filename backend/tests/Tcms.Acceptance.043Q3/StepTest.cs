using System.Text;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Cut;
using Tcms.IntegrationTests.Acceptance.Needs;
using Tcms.IntegrationTests.Acceptance.Sorting;
using Tcms.IntegrationTests.Acceptance.Stacks;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Testing;

/// <summary>
/// The base of Q3's tests: plan 041's <see cref="CutTest"/> with an <c>Accounts</c> area. A release is cut through <c>cutRelease</c>,
/// and every verdict, mark, smoke test and close goes through its operation.
/// </summary>
public abstract class StepTest : CutTest
{
    protected Guid Accounts { get; private set; }

    protected StepClient MemberSteps => StepsAs(World.Member);

    protected StepClient ManagerSteps => StepsAs(World.Manager);

    protected StepProbe Rows => new(Suite.OwnerConnectionString, World.Company);

    [SetUp]
    public async Task SeedTheAccountsAreaAsync() =>
        Accounts = await Seed.FeatureValueAsync(
            World.Company, World.Project, null, "Accounts", "accounts", null, 3, false, Cancellation);

    protected StepClient StepsAs(StackActor actor)
    {
        ArgumentNullException.ThrowIfNull(actor);
        return new StepClient(Api, actor.Token);
    }

    protected StepVerdictClient StepVerdictsAs(StackActor actor)
    {
        ArgumentNullException.ThrowIfNull(actor);
        return new StepVerdictClient(Api, actor.Token);
    }

    /// <summary>The Member testing the release.</summary>
    protected StepVerdictFlow Tester(Guid releaseId) =>
        new(StepVerdictsAs(World.Member), CutsAs(World.Member), releaseId, Cancellation);

    protected async Task<StepShop> StepShopAsync()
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
        return new StepShop(backend, cut.Next.Id, keys);
    }

    protected async Task<StepWebShop> StepWebShopAsync()
    {
        var frontend = await Flow.StackAsync("Frontend", "3.1.0");
        var eleven = await FileAsync("Task", "Web: refund button", Payments, Customers);
        var twelve = await FileAsync("Task", "Web: history list");
        foreach (var key in new[] { eleven, twelve })
        {
            await InAsync(key, frontend);
            await DoneAsync(key);
        }

        var cut = await CutAsync(frontend.Release);
        return new StepWebShop(frontend, cut.Next.Id, eleven, twelve);
    }

    /// <summary>The test cases' <c>V-PLAIN</c>: 1, 3, 4, 5 and 8 passed, 2 failed, 9 and 10 to test. Not passed: 2, 9, 10.</summary>
    protected async Task StepPlainAsync(StepShop shop)
    {
        ArgumentNullException.ThrowIfNull(shop);
        var tester = Tester(shop.Backend.Release);
        await tester.PassAsync(shop.Of(1, 3, 4, 5, 8));
        await tester.FailAsync(shop[2], "Receipt total is wrong");
    }

    /// <summary>
    /// The test cases' <c>V-STATES</c>: 1, 3 and 8 passed, 2 failed, 4 failed and done again, 5 not tested, 9 and 10 to test. Not
    /// passed: 2, 4, 5, 9, 10.
    /// </summary>
    protected async Task StepStatesAsync(StepShop shop)
    {
        ArgumentNullException.ThrowIfNull(shop);
        var tester = Tester(shop.Backend.Release);
        await tester.PassAsync(shop[1]);
        await tester.FailAsync(shop[2], "Receipt total is wrong");
        await tester.PassApiOnlyAsync(shop[3]);
        await tester.FailAsync(shop[4], "Reset link is dead", "API_ONLY");
        await StepLetTimePassAsync();
        await StepMoveAsync(shop[4], IssueStatusRole.DONE);
        await tester.NotTestedAsync(shop[5], "No test account");
        await tester.PassAsync(shop[8]);
    }

    protected async Task<ReleaseContents> StepMarkAsync(Guid releaseId, params string[] unpassedKeys) =>
        (await MemberSteps.MarkAsync(releaseId, StepBodies.Step(unpassedKeys), Cancellation)).Releases[0];

    protected Task<SmokeTest> StepSmokeAsync(Guid releaseId) =>
        MemberSteps.SmokeAsync(releaseId, StepBodies.Smoke("PASS"), Cancellation);

    protected async Task<ReleaseContents> StepCloseAsync(Guid releaseId, params string[] unpassedKeys) =>
        (await MemberSteps.CloseAsync(releaseId, StepBodies.Step(unpassedKeys), Cancellation)).Releases[0];

    /// <summary>The answers to a mark, an undo, a smoke test and a close of the release, in that order.</summary>
    protected async Task<string[]> StepEveryStepAsync(StepClient steps, Guid releaseId)
    {
        ArgumentNullException.ThrowIfNull(steps);
        var mark = await steps.MarkRawAsync(releaseId, StepBodies.Step([]), Cancellation);
        var unmark = await steps.UnmarkRawAsync(releaseId, Cancellation);
        var smoke = await steps.SmokeRawAsync(releaseId, StepBodies.Smoke("PASS"), Cancellation);
        var close = await steps.CloseRawAsync(releaseId, StepBodies.Step([]), Cancellation);
        return [StepAnswers.Of(mark), StepAnswers.Of(unmark), StepAnswers.Of(smoke), StepAnswers.Of(close)];
    }

    /// <summary>The same request from the Manager's assistant, the Member's assistant and the CI credential.</summary>
    protected async Task<string[]> StepByTokensAsync(Func<StepClient, Task<RestResponse>> send)
    {
        ArgumentNullException.ThrowIfNull(send);
        var answers = new List<string>();
        foreach (var actor in new[] { World.ManagerAssistant, World.MemberAssistant, World.Ci })
        {
            answers.Add(StepAnswers.Of(await send(StepsAs(actor))));
        }

        return [.. answers];
    }

    /// <summary>
    /// A minute passes for what testing compares (test plan 043 §8): the harness clock stands still and is shared, so the checks, the
    /// production marks and the issues' status times move back together instead. What was equal stays equal, what happens next is later.
    /// </summary>
    protected async Task StepLetTimePassAsync()
    {
        await SqlAsync("UPDATE release_check SET created_at = created_at - interval '1 minute', moved_at = moved_at - interval '1 minute'");
        await SqlAsync("UPDATE release SET production_at = production_at - interval '1 minute' WHERE production_at IS NOT NULL");
        await SqlAsync("UPDATE issue SET status_entered_at = status_entered_at - interval '1 minute', done_at = done_at - interval '1 minute'");
    }

    /// <summary>The Member moves the issue by hand to the status holding <paramref name="role"/>.</summary>
    protected async Task StepMoveAsync(string key, IssueStatusRole role)
    {
        var workflow = await Api.Workflows(World.Manager.Token).GetAsync(World.Project, Cancellation);
        await Api.Issues(World.Member.Token).TransitionAsync(key, workflow.Statuses.Single(status => status.Role == role).Id, Cancellation);
    }

    protected async Task StepMustTestAsync(bool value, StackActor actor, params string[] keys)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(keys);
        foreach (var key in keys)
        {
            await Api.Issues(actor.Token).UpdateAsync(key, StepBodies.MustTest(value), Cancellation);
        }
    }

    /// <summary>A Task that carries <paramref name="stack"/> and is in no release.</summary>
    protected async Task<string> StepUnreleasedAsync(string title, Guid stack)
    {
        var key = await FileAsync("Task", title);
        await Seed.PlaceIssueRowAsync(World.Company, key, stack, null, null, Cancellation);
        return key;
    }

    /// <summary>The Member adds "<paramref name="key"/> needs <paramref name="needsKey"/>".</summary>
    protected Task StepNeedAsync(string key, string needsKey) =>
        new JointNeedClient(Api, World.Member.Token).AddAsync(key, needsKey, Cancellation);

    /// <summary>The first need the issue's own page lists.</summary>
    protected async Task<NeedLink> StepFirstNeedAsync(string key) =>
        (await Api.Issues(World.Member.Token).GetAsync(key, Cancellation)).Needs[0];

    /// <summary>A draft of the eleven bytes <c>hello world</c>, uploaded by the Member.</summary>
    protected async Task<Guid> StepDraftAsync(string filename, string contentType)
    {
        var draft = await Api.Uploads(World.Member.Token).DraftAsync(
            World.Project, filename, contentType, Encoding.UTF8.GetBytes("hello world"), Cancellation);
        return draft.Id;
    }

    /// <summary>The issue's audit rows recorded as <paramref name="action"/>: its history.</summary>
    protected async Task<IReadOnlyList<ApplyAudit>> StepHistoryAsync(string key, string action)
    {
        var rows = await new ApplyProbe(Suite.SuperuserConnectionString, World.Company).HistoryAsync(key, Cancellation);
        return rows.Where(row => row.Action == action).ToList();
    }

    protected Task<IReadOnlyList<AuditRow>> StepRecordsAsync(string action) =>
        Access.AuditRowsAsync(World.Company, action, Cancellation);

    /// <summary>The release's row held by another writer, so what is sent next queues behind it in the order sent.</summary>
    protected Task<RunRowLock> HoldTheReleaseAsync(Guid releaseId) =>
        RunRowLock.HoldAsync(
            Suite.OwnerConnectionString, World.Company, releaseId, "SELECT id FROM release WHERE id = @run FOR UPDATE", Cancellation);

    /// <summary>Where each issue is, in the order asked: its release, and whether its work is in it.</summary>
    protected async Task<(Guid? ReleaseId, bool Included)[]> StepPlacementsAsync(params string[] keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        var placements = new List<(Guid? ReleaseId, bool Included)>();
        foreach (var key in keys)
        {
            var placement = await PlacementAsync(key);
            placements.Add((placement.ReleaseId, placement.IncludedAt is not null));
        }

        return [.. placements];
    }
}

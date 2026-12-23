using System.Text;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Packs;
using Tcms.IntegrationTests.Acceptance.Runbooks;
using Tcms.IntegrationTests.Acceptance.Stacks;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Findings;

/// <summary>
/// The base of Q3's tests (plan 046): TD2's <c>CUT</c>, fresh for every test, over plan 045's <see cref="RunStartTest"/>. A test that
/// needs findings starts run 1 as the tester's assistant and records them through the API. The cases' <c>Mara</c> is
/// <see cref="StacksWorld.Manager"/>, <c>Milo</c> is <see cref="StacksWorld.Member"/> and <c>Nora</c> the tester.
/// </summary>
public abstract class ReadFindingTest : RunStartTest
{
    private ReadFindingShop? shop;

    protected ReadFindingShop Shop => shop ?? throw new InvalidOperationException("The cut is not seeded.");

    protected ReadFindingClient MemberFindings => ReadFindingsAs(World.Member);

    protected ReadFindingClient NoraFindings => ReadFindingsAs(Nora);

    protected ReadFindingClient NoraAssistantFindings => ReadFindingsAs(NoraAssistant);

    [SetUp]
    public async Task SeedTheCutAsync()
    {
        var accounts = await Seed.FeatureValueAsync(
            World.Company, World.Project, null, "Accounts", "accounts", null, 3, false, Cancellation);
        var story = await FileAsync("Story", "Refund a card payment", Payments);
        var task = await FileAsync("Sub-task", "Refund endpoint", parentKey: story);
        var bug = await FileAsync("Bug", ReadFindingBodies.F4Title, Payments);
        var receipt = await FileAsync("Story", "Email the receipt", accounts);
        foreach (var key in new[] { story, task, bug, receipt })
        {
            await InAsync(key, Backend);
            await DoneAsync(key);
        }

        await CutAsync(Release);
        shop = new ReadFindingShop(story, task, bug, receipt);
        await RunStartSheetAsync(story);
        await RunStartSheetAsync(bug);
    }

    protected ReadFindingClient ReadFindingsAs(StackActor actor)
    {
        ArgumentNullException.ThrowIfNull(actor);
        return new ReadFindingClient(Api, actor.Token, Release);
    }

    /// <summary>A run of <c>Payments</c> part 1; the one before it, if there is one, is abandoned.</summary>
    protected Task<RunbookRun> ReadStartRunAsync(RunStartClient runs)
    {
        ArgumentNullException.ThrowIfNull(runs);
        return runs.StartAsync(Release, ReadFindingBodies.Start(Payments), Cancellation);
    }

    /// <summary><c>F1</c> to <c>F4</c>, recorded on run 1 by the tester's assistant, which started it.</summary>
    protected async Task<ReadFindingFour> ReadRecordFourAsync()
    {
        var run = await ReadStartRunAsync(NoraAssistantRuns);
        var one = await NoraAssistantFindings.RecordAsync(run.Id, ReadFindingBodies.F1(Shop.Story), Cancellation);
        var two = await NoraAssistantFindings.RecordAsync(run.Id, ReadFindingBodies.F2(Shop.Story), Cancellation);
        var three = await NoraAssistantFindings.RecordAsync(run.Id, ReadFindingBodies.F3(), Cancellation);
        var four = await NoraAssistantFindings.RecordAsync(run.Id, ReadFindingBodies.F4(Shop.Bug), Cancellation);
        return new ReadFindingFour(one, two, three, four);
    }

    /// <summary>The Member logs <paramref name="finding"/> as a new bug; the finding, which names the bug.</summary>
    protected async Task<Finding> ReadLogAsNewBugAsync(Finding finding)
    {
        ArgumentNullException.ThrowIfNull(finding);
        var logged = await MemberFindings.LogAsync(finding.Id, ReadFindingBodies.NewBug(finding.RowVersion), Cancellation);
        Assert.That(logged.IssueKey, Is.Not.Null, "the bug the finding became");
        return logged;
    }

    /// <summary>Makes <paramref name="finding"/> the older one by SQL: the harness clock stands still.</summary>
    protected Task ReadMakeOlderAsync(Finding finding)
    {
        ArgumentNullException.ThrowIfNull(finding);
        return SqlAsync(
            "UPDATE release_finding SET created_at = created_at - interval '1 minute' WHERE id = @id", ("id", finding.Id));
    }

    protected Task<Issue> ReadIssueAsync(string? key) => Api.Issues(World.Member.Token).GetAsync(key!, Cancellation);

    protected async Task<Guid> ReadDraftAsync(StackActor actor, string filename, string content)
    {
        ArgumentNullException.ThrowIfNull(actor);
        var draft = await Api.Uploads(actor.Token).DraftAsync(
            World.Project, filename, "image/png", Encoding.UTF8.GetBytes(content), Cancellation);
        return draft.Id;
    }

    protected Task<string> ReadPromptAsync() =>
        new PackPromptClient(Api, World.Member.Token).PromptAsync(Release, Payments, 1, Cancellation);
}

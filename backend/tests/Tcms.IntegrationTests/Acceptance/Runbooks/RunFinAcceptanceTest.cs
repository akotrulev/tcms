using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Cut;
using Tcms.IntegrationTests.Acceptance.Packs;
using Tcms.IntegrationTests.Acceptance.Stacks;
using Tcms.IntegrationTests.Acceptance.Testing;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Runbooks;

/// <summary>
/// The base of Q3's tests (plan 045): the cases' <c>CUT</c> and <c>BOOK</c>, fresh for every test, over plan 044's
/// <see cref="PackEntryTest"/>. The cases' tester Nora is <c>World.Member</c> with her assistant <c>World.MemberAssistant</c>, who starts
/// and reports unless a test says otherwise; the Manager Mara is <c>World.Manager</c>. Everything is arranged through the API: the release
/// is cut through <c>cutRelease</c>. The one thing staged by SQL is time, because the harness clock stands still.
/// </summary>
public abstract class RunFinAcceptanceTest : PackEntryTest
{
    private RunFinShop? shop;
    private Dictionary<string, Guid> tests = [];

    protected RunFinShop Shop => shop ?? throw new InvalidOperationException("The cut is not seeded; SeedTheCutAndTheBookAsync has not run.");

    /// <summary>The cases' <c>Nora-A</c>.</summary>
    protected RunFinClient Starter => RunsAs(World.MemberAssistant);

    [SetUp]
    public async Task SeedTheCutAndTheBookAsync()
    {
        tests = [];
        var accounts = await Seed.FeatureValueAsync(
            World.Company, World.Project, null, "Accounts", "accounts", null, 3, false, Cancellation);
        var keys = await SeedTheIssuesAsync(accounts);
        var cut = await CutAsync(Release);
        await new AreaClient(Api, World.Manager.Token).MovePartAsync(Release, keys[10], 2, Cancellation);
        await SeedTheSheetAsync(keys);
        await SeedTheBookAsync(keys, accounts);
        shop = new RunFinShop(keys, accounts, cut.Next.Id, tests);
    }

    protected RunFinClient RunsAs(StackActor actor)
    {
        ArgumentNullException.ThrowIfNull(actor);
        return new RunFinClient(Api, actor.Token);
    }

    /// <summary>Another test of the Payments runbook, written by the Manager, held under <paramref name="name"/>.</summary>
    protected Task RunFinAddTestAsync(string name, string title, params CaseBody[] carries) =>
        AddBookTestAsync(name, Payments, title, carries);

    /// <summary>The starter takes Payments part 1 and reports nothing yet.</summary>
    protected Task<RunbookRun> RunFinStartAsync() =>
        Starter.StartAsync(Release, RunFinBodies.Start(Payments, 1), Cancellation);

    protected async Task RunFinSendAsync(Guid runId, params RunFinSaw[] results)
    {
        ArgumentNullException.ThrowIfNull(results);
        foreach (var saw in results)
        {
            await Starter.ResultAsync(Release, runId, Shop.Tests[saw.Test], RunFinBodies.Result(saw), Cancellation);
        }
    }

    /// <summary>A started run of Payments part 1 with these results, not finished.</summary>
    protected async Task<Guid> RunFinReportAsync(params RunFinSaw[] results)
    {
        var run = await RunFinStartAsync();
        await RunFinSendAsync(run.Id, results);
        return run.Id;
    }

    /// <summary>The starter finishes; then time passes; answers the run as <c>getRunbookRun</c> reads it.</summary>
    protected async Task<RunbookRun> RunFinFinishAsync(Guid runId, CaseBody? finish = null)
    {
        await Starter.FinishAsync(Release, runId, finish ?? RunFinBodies.Finish(), Cancellation);
        await RunFinLetTimePassAsync();
        return await RunFinReadAsync(runId);
    }

    /// <summary>One whole run of Payments part 1: start, results, finish.</summary>
    protected async Task<RunbookRun> RunFinRunAsync(params RunFinSaw[] results) =>
        await RunFinFinishAsync(await RunFinReportAsync(results));

    /// <summary>One whole run of Payments part 1 whose finish says <paramref name="finish"/>.</summary>
    protected async Task<RunbookRun> RunFinRunAsync(CaseBody finish, params RunFinSaw[] results) =>
        await RunFinFinishAsync(await RunFinReportAsync(results), finish);

    /// <summary>TD2's reference run <c>W-RUN1</c>, without its screenshot.</summary>
    protected Task<RunbookRun> RunFinReferenceRunAsync() =>
        RunFinRunAsync(
            RunFinBodies.Finish(
                issues: [RunFinBodies.Issue(Shop[4], "PASS", "CI run 4812 on main passed")],
                assumptions:
                [
                    RunFinBodies.Assumption(
                        Shop[1], "Is a refund of exactly 500.00 EUR approved by one person?", "Yes, one approver is enough.", "Yes"),
                    RunFinBodies.Assumption(null, "Which browser is used?", "Chrome", null),
                ],
                deviations: [RunFinBodies.Deviation("T4 not run", "no declined card")],
                leftBehind: "Two test refunds in the sandbox shop"),
            RunFinSaw.Passed("T1", "Second approver asked at 512.00 EUR"),
            RunFinSaw.PassedApi("T2", "Day 31 refund answered 422"),
            RunFinSaw.Passed("T3", "Receipt arrived at ana@test.example"),
            RunFinSaw.NotRun("T4", "No declined test card"),
            RunFinSaw.Passed("T5", "30 days listed"),
            RunFinSaw.Failed("T7", "Amount column shows 812.5"),
            RunFinSaw.PassedApi("T8", "Fee total 4.20"));

    protected Task<RunbookRun> RunFinReadAsync(Guid runId) => Starter.GetAsync(Release, runId, Cancellation);

    protected RunIssue RunFinIssue(RunbookRun run, int number)
    {
        ArgumentNullException.ThrowIfNull(run);
        var key = Shop[number];
        var rows = run.Issues.Where(issue => issue.Key == key).ToList();
        Assert.That(rows, Has.Count.EqualTo(1), $"DPT-{number} ({key}) has one row in run {run.Number}");
        return rows[0];
    }

    /// <summary>The outcome of one issue and what became of it.</summary>
    protected (RunIssueResult Result, CheckedSurface? Checked, RunWaitingReason? Waiting, bool Recorded) RunFinOutcome(
        RunbookRun run, int number)
    {
        var issue = RunFinIssue(run, number);
        return (issue.Result, issue.Checked, issue.Waiting, issue.Recorded);
    }

    /// <summary>The issue's verdicts, newest first.</summary>
    protected Task<IReadOnlyList<TestVerdict>> RunFinVerdictsAsync(int number) => VerdictHistoryAsync(Shop[number]);

    protected Task<string> RunFinStatusAsync(int number) => VerdictStatusAsync(Shop[number]);

    /// <summary>A person records over whatever the issue holds, then time passes. The Member unless <paramref name="by"/> is named.</summary>
    protected async Task RunFinRecordAsync(
        int number, string result, string? surface, string? note, Guid? runId = null, StackActor? by = null)
    {
        var current = (await RunFinVerdictsAsync(number)).Select(verdict => (Guid?)verdict.Id).FirstOrDefault();
        var body = VerdictBodies.Of(result, surface, note, current);
        if (runId is not null)
        {
            body.With("runId", runId);
        }

        await VerdictsAs(by ?? World.Member).RecordAsync(Release, Shop[number], body, Cancellation);
        await RunFinLetTimePassAsync();
    }

    /// <summary>The Member clears the issue's verdict, then time passes.</summary>
    protected async Task RunFinClearAsync(int number)
    {
        var current = (await RunFinVerdictsAsync(number))[0].Id;
        await MemberVerdicts.ClearAsync(Release, Shop[number], current, Cancellation);
        await RunFinLetTimePassAsync();
    }

    /// <summary>The cases' <c>FIXED(k)</c>: the Member moves a failed issue to Done again, so it reads Ready to re-test.</summary>
    protected async Task RunFinDoneAgainAsync(int number)
    {
        await VerdictMoveAsync(Shop[number], IssueStatusRole.DONE);
        await RunFinLetTimePassAsync();
    }

    /// <summary>
    /// A minute passes (test plan 045 §8): the harness clock stands still, so the checks, the issues' status times and the runs move back
    /// together instead. What was equal stays equal, and what happens next is later.
    /// </summary>
    protected async Task RunFinLetTimePassAsync()
    {
        await VerdictLetTimePassAsync();
        await SqlAsync(
            "UPDATE runbook_run SET started_at = started_at - interval '1 minute', finished_at = finished_at - interval '1 minute'");
    }

    /// <summary>The cases' <c>CLOSE</c>: DPT-3 passed, marked in production, a passed smoke test, closed.</summary>
    protected async Task RunFinCloseAsync()
    {
        await RunFinRecordAsync(3, "PASS", "SCREEN", null, by: World.Manager);
        var steps = new StepClient(Api, World.Manager.Token);
        var unpassed = (await ContentsAsync(Release)).Issues
            .Where(issue => issue.TestState != IssueTestState.PASSED)
            .Select(issue => issue.Key)
            .ToArray();
        await steps.MarkAsync(Release, StepBodies.Step(unpassed), Cancellation);
        await steps.SmokeAsync(Release, StepBodies.Smoke("PASS"), Cancellation);
        await steps.CloseAsync(Release, StepBodies.Step(unpassed), Cancellation);
    }

    /// <summary>The Manager saves the sheet entry again over the one that stands.</summary>
    protected async Task RunFinRewriteSheetAsync(int number, params RunFinCheck[] checks)
    {
        var pack = await ManagerPacks.PackAsync(Release, Payments, 1, Cancellation);
        var lockVersion = pack.Issues.Single(issue => issue.Key == Shop[number]).Entry?.LockVersion;
        await SaveSheetAsync(Shop[number], RunFinBodies.Sheet(checks).With("lockVersion", lockVersion));
    }

    /// <summary><c>DPT-1</c> to <c>DPT-12</c>, all Done: the first eleven in Backend's open release, the twelfth in Frontend's.</summary>
    private async Task<IReadOnlyList<string>> SeedTheIssuesAsync(Guid accounts)
    {
        var frontend = await Flow.StackAsync("Frontend", "3.1.0");
        var story = await FileAsync("Story", "Refund a card payment", Payments);
        string[] keys =
        [
            story,
            await FileAsync("Task", "Email the receipt", Payments),
            await FileAsync("Task", "Staff refund list", Payments),
            await FileAsync("Task", "Cache the build in CI", Payments),
            await FileAsync("Task", "Export payments as CSV", Payments),
            await FileAsync("Task", "Reset a password by email", accounts),
            await FileAsync("Task", "Delete stale sessions nightly"),
            await FileAsync("Task", "Refund fee report", Payments),
            await FileAsync("Task", "Payment search", Payments),
            await FileAsync("Sub-task", "Refund endpoint", parentKey: story),
            await FileAsync("Task", "Payout list", Payments),
            await FileAsync("Task", "Receipt download button"),
        ];
        foreach (var key in keys)
        {
            await InAsync(key, key == keys[11] ? frontend : Backend);
            await DoneAsync(key);
        }

        await Api.Issues(World.Manager.Token).UpdateAsync(keys[2], VerdictBodies.MustTest(true), Cancellation);
        return keys;
    }

    /// <summary>The sheet, saved by the Manager. <c>DPT-8</c> has no entry.</summary>
    private async Task SeedTheSheetAsync(IReadOnlyList<string> keys)
    {
        (int Number, CaseBody Entry)[] entries =
        [
            (1, RunFinBodies.Sheet(RunFinCheck.K1, RunFinCheck.K2)),
            (2, RunFinBodies.Sheet(RunFinCheck.K3, RunFinCheck.K4, RunFinCheck.K5, RunFinCheck.K6, RunFinCheck.K7)),
            (3, RunFinBodies.Sheet(RunFinCheck.K8, RunFinCheck.K9)),
            (4, RunFinBodies.Sheet(RunFinCheck.K10).With("evidenceOnly", true)),
            (5, RunFinBodies.Sheet(RunFinCheck.K11, RunFinCheck.K12).With("noScreen", true)),
            (6, RunFinBodies.Sheet(RunFinCheck.K13)),
            (7, RunFinBodies.Sheet(RunFinCheck.K14)),
            (9, RunFinBodies.Sheet()),
            (11, RunFinBodies.Sheet(RunFinCheck.K15)),
        ];
        foreach (var (number, entry) in entries)
        {
            await SaveSheetAsync(keys[number - 1], entry);
        }
    }

    /// <summary>The Payments runbook, <c>T1</c> to <c>T9</c>, and the Accounts one, written by the Manager.</summary>
    private async Task SeedTheBookAsync(IReadOnlyList<string> keys, Guid accounts)
    {
        CaseBody Carry(int number, RunFinCheck check) => RunFinBodies.Carry(keys[number - 1], check);
        CaseBody Whole(int number) => RunFinBodies.CarryIssue(keys[number - 1]);

        await AddBookTestAsync("T1", Payments, "Refund above the limit", Carry(1, RunFinCheck.K1));
        await AddBookTestAsync("T2", Payments, "Late refund", Carry(1, RunFinCheck.K2));
        await AddBookTestAsync(
            "T3", Payments, "Receipt is sent", Carry(2, RunFinCheck.K3), Carry(2, RunFinCheck.K4), Carry(2, RunFinCheck.K5));
        await AddBookTestAsync("T4", Payments, "Receipt edge cases", Carry(2, RunFinCheck.K6), Carry(2, RunFinCheck.K7));
        await AddBookTestAsync("T5", Payments, "Refund list", Carry(3, RunFinCheck.K8), Carry(3, RunFinCheck.K9));
        await AddBookTestAsync("T6", Payments, "Build cache", Whole(4));
        await AddBookTestAsync("T7", Payments, "CSV export", Carry(5, RunFinCheck.K11), Carry(5, RunFinCheck.K12));
        await AddBookTestAsync("T8", Payments, "Fee report", Whole(8));
        await AddBookTestAsync("T9", Payments, "Payment search", Whole(9));
        await AddBookTestAsync("Accounts T1", accounts, "Reset link", Carry(6, RunFinCheck.K13));
    }

    private async Task AddBookTestAsync(string name, Guid area, string title, params CaseBody[] carries)
    {
        var added = await RunsAs(World.Manager)
            .AddTestAsync(World.Project, area, RunFinBodies.RunbookTest(title, carries), Cancellation);
        tests[name] = added.Id;
    }

    private async Task SaveSheetAsync(string key, CaseBody entry)
    {
        var saved = await ManagerPacks.SaveRawAsync(Release, key, entry, Cancellation);
        Assert.That(saved.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"savePackEntry {key} {entry.ToJson()}: {saved.Content}");
    }
}

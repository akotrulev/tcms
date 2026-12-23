using System.Net;
using System.Text;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Cut;
using Tcms.IntegrationTests.Acceptance.Packs;
using Tcms.IntegrationTests.Acceptance.Stacks;
using Tcms.IntegrationTests.Acceptance.Testing;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Acceptance.Runbooks;

/// <summary>
/// The base of Q4's tests (plan 045), over plan 044's <see cref="PackEntryTest"/>. TD2's tester <c>Nora</c> is a second Member, who starts,
/// reports and records; <c>Milo</c> is <see cref="StacksWorld.Member"/> and <c>Mara</c> is <see cref="StacksWorld.Manager"/>. Everything is
/// arranged through the API; the one thing staged by SQL is time, because the harness clock stands still.
/// </summary>
public abstract class RunRdAcceptanceTest : PackEntryTest
{
    private readonly Dictionary<int, string> depot = [];
    private readonly Dictionary<string, Guid> tests = [];
    private StackActor? nora;
    private StackActor? noraAssistant;

    protected Guid Accounts { get; private set; }

    protected StackActor Nora => nora ?? throw new InvalidOperationException("The tester is not seeded.");

    protected StackActor NoraAssistant => noraAssistant ?? throw new InvalidOperationException("The tester is not seeded.");

    [SetUp]
    public async Task SeedTheTesterAsync()
    {
        depot.Clear();
        tests.Clear();
        Accounts = await Seed.FeatureValueAsync(
            World.Company, World.Project, null, "Accounts", "accounts", null, 3, false, Cancellation);
        var id = await Seed.TrackerMemberAsync(
            World.Company, "Nora Tester", RoleIds.Member, [World.Project, World.OtherProject], Cancellation);
        var session = await IssuedSessionAsync(id, World.Company);
        var assistant = await Api.Assistants(session).ConnectAsync(
            new AssistantInput("nora-bot", World.Project), HttpStatusCode.Created, Cancellation);
        nora = new StackActor(id, session);
        noraAssistant = new StackActor(id, assistant.Secret);
    }

    protected RunRdClient RunsAs(StackActor actor)
    {
        ArgumentNullException.ThrowIfNull(actor);
        return new RunRdClient(Api, actor.Token);
    }

    /// <summary>The key of the cases' <c>DPT-n</c>.</summary>
    protected string Dpt(int number) => depot[number];

    /// <summary>
    /// The cases' <c>CUT</c>: <c>DPT-1</c> to <c>DPT-9</c> and <c>DPT-11</c>, all Done, DPT-3 must-test, cut by the Manager; DPT-11 moved to
    /// Payments part 2; every entry but DPT-8's saved.
    /// </summary>
    protected async Task RunRdCutTheDepotAsync()
    {
        (int Number, string Type, string Title, Guid? Area)[] issues =
        [
            (1, "Story", "Refund a card payment", Payments),
            (2, "Task", "Email the receipt", Payments),
            (3, "Task", "Staff refund list", Payments),
            (4, "Task", "Cache the build in CI", Payments),
            (5, "Task", "Export payments as CSV", Payments),
            (6, "Task", "Reset a password by email", Accounts),
            (7, "Task", "Delete stale sessions nightly", null),
            (8, "Task", "Refund fee report", Payments),
            (9, "Task", "Payment search", Payments),
            (11, "Task", "Payout list", Payments),
        ];
        foreach (var (number, type, title, area) in issues)
        {
            var key = await FileAsync(type, title, area);
            depot[number] = key;
            await InAsync(key, Backend);
            await DoneAsync(key);
        }

        await Api.Issues(World.Manager.Token).UpdateAsync(Dpt(3), VerdictBodies.MustTest(true), Cancellation);
        await CutAsync(Release);
        await new AreaClient(Api, World.Manager.Token).MovePartAsync(Release, Dpt(11), 2, Cancellation);

        (int Number, CaseBody Entry)[] entries =
        [
            (1, RunRdBodies.Checks(RunRdCheck.K1, RunRdCheck.K2)),
            (2, RunRdBodies.Checks(RunRdCheck.K3, RunRdCheck.K4, RunRdCheck.K5, RunRdCheck.K6, RunRdCheck.K7)),
            (3, RunRdBodies.Checks(RunRdCheck.K8, RunRdCheck.K9)),
            (4, RunRdBodies.Checks(RunRdCheck.K10).With("evidenceOnly", true)),
            (5, RunRdBodies.Checks(RunRdCheck.K11, RunRdCheck.K12).With("noScreen", true)),
            (6, RunRdBodies.Checks(RunRdCheck.K13)),
            (7, RunRdBodies.Checks(RunRdCheck.K14)),
            (9, RunRdBodies.Checks()),
            (11, RunRdBodies.Checks(RunRdCheck.K15)),
        ];
        foreach (var (number, entry) in entries)
        {
            await RunRdSaveSheetAsync(Dpt(number), entry);
        }
    }

    /// <summary>The cases' <c>BOOK</c>: the Payments runbook, <c>T1</c> to <c>T9</c>, and the Accounts one, written by the Manager.</summary>
    protected async Task RunRdWriteTheBookAsync()
    {
        CaseBody Carry(int number, RunRdCheck check) => RunRdBodies.Carry(Dpt(number), check);
        CaseBody Whole(int number) => RunRdBodies.CarryIssue(Dpt(number));

        await RunsAs(World.Manager).SetNotesAsync(World.Project, Payments, RunRdBodies.Notes(), Cancellation);
        await RunRdAddTestAsync("T1", Payments, "Refund above the limit", Carry(1, RunRdCheck.K1));
        await RunRdAddTestAsync("T2", Payments, "Late refund", Carry(1, RunRdCheck.K2));
        await RunRdAddTestAsync(
            "T3", Payments, "Receipt is sent", Carry(2, RunRdCheck.K3), Carry(2, RunRdCheck.K4), Carry(2, RunRdCheck.K5));
        await RunRdAddTestAsync("T4", Payments, "Receipt edge cases", Carry(2, RunRdCheck.K6), Carry(2, RunRdCheck.K7));
        await RunRdAddTestAsync("T5", Payments, "Refund list", Carry(3, RunRdCheck.K8), Carry(3, RunRdCheck.K9));
        await RunRdAddTestAsync("T6", Payments, "Build cache", Whole(4));
        await RunRdAddTestAsync("T7", Payments, "CSV export", Carry(5, RunRdCheck.K11), Carry(5, RunRdCheck.K12));
        await RunRdAddTestAsync("T8", Payments, "Fee report", Whole(8));
        await RunRdAddTestAsync("T9", Payments, "Payment search", Whole(9));
        await RunsAs(World.Manager).SetNotesAsync(World.Project, Accounts, RunRdBodies.Notes(), Cancellation);
        await RunRdAddTestAsync("Accounts T1", Accounts, "Reset link", Carry(6, RunRdCheck.K13));
    }

    /// <summary>A test the Manager adds to the runbook of <paramref name="areaId"/>, held under <paramref name="name"/>.</summary>
    protected async Task RunRdAddTestAsync(string name, Guid areaId, string title, params CaseBody[] carries)
    {
        var added = await RunsAs(World.Manager)
            .AddTestAsync(World.Project, areaId, RunRdBodies.RunbookTest(title, carries), Cancellation);
        tests[name] = added.Id;
    }

    protected async Task<Guid> RunRdStartAsync(StackActor tester, Guid areaId, int part) =>
        (await RunsAs(tester).StartAsync(Release, RunRdBodies.Start(areaId, part), Cancellation)).Id;

    /// <summary>The tester reports each result, its file uploaded as a draft first.</summary>
    protected async Task RunRdReportAsync(StackActor tester, Guid runId, params RunRdSaw[] results)
    {
        ArgumentNullException.ThrowIfNull(tester);
        ArgumentNullException.ThrowIfNull(results);
        foreach (var saw in results)
        {
            var drafts = new List<Guid>();
            if (saw.File is not null)
            {
                var draft = await Api.Uploads(tester.Token)
                    .DraftAsync(World.Project, saw.File, "image/png", Encoding.UTF8.GetBytes("hello world"), Cancellation);
                drafts.Add(draft.Id);
            }

            await RunsAs(tester).ResultAsync(Release, runId, tests[saw.Test], RunRdBodies.Result(saw, drafts), Cancellation);
        }
    }

    /// <summary>The tester finishes, then time passes.</summary>
    protected async Task RunRdFinishAsync(StackActor tester, Guid runId, CaseBody? finish = null)
    {
        await RunsAs(tester).FinishAsync(Release, runId, finish ?? new CaseBody(), Cancellation);
        await RunRdLetTimePassAsync();
    }

    /// <summary>One whole run of one part: start, results, finish. Its id.</summary>
    protected async Task<Guid> RunRdRunAsync(StackActor tester, Guid areaId, int part, params RunRdSaw[] results)
    {
        var runId = await RunRdStartAsync(tester, areaId, part);
        await RunRdReportAsync(tester, runId, results);
        await RunRdFinishAsync(tester, runId);
        return runId;
    }

    /// <summary>TD2's <c>RUN1</c>: <c>CUT</c>, <c>BOOK</c> and the run of <c>W-RUN1</c> by <c>Nora-A</c>. Its id.</summary>
    protected async Task<Guid> RunRdReferenceRunAsync()
    {
        await RunRdCutTheDepotAsync();
        await RunRdWriteTheBookAsync();
        var runId = await RunRdStartAsync(NoraAssistant, Payments, 1);
        await RunRdReportAsync(
            NoraAssistant,
            runId,
            RunRdSaw.Passed("T1", "Second approver asked at 512.00 EUR"),
            RunRdSaw.PassedApi("T2", "Day 31 refund answered 422"),
            RunRdSaw.Passed("T3", "Receipt arrived at ana@test.example"),
            RunRdSaw.NotRun("T4", "No declined test card"),
            RunRdSaw.Passed("T5", "30 days listed"),
            RunRdSaw.Failed("T7", "Amount column shows 812.5") with { File = "csv.png" },
            RunRdSaw.PassedApi("T8", "Fee total 4.20"));
        await RunRdFinishAsync(NoraAssistant, runId, RunRdBodies.ReferenceFinish(Dpt(1), Dpt(4)));
        return runId;
    }

    /// <summary>A person records over whatever the issue holds, then time passes. Nora unless <paramref name="by"/> is named.</summary>
    protected async Task RunRdRecordAsync(
        string key, string result, string? surface, string? note, Guid? runId = null, StackActor? by = null)
    {
        var current = (await VerdictHistoryAsync(key)).Select(verdict => (Guid?)verdict.Id).FirstOrDefault();
        var body = VerdictBodies.Of(result, surface, note, current);
        if (runId is not null)
        {
            body.With("runId", runId);
        }

        await VerdictsAs(by ?? Nora).RecordAsync(Release, key, body, Cancellation);
        await RunRdLetTimePassAsync();
    }

    /// <summary>Nora clears the issue's verdict, then time passes.</summary>
    protected async Task RunRdClearAsync(string key)
    {
        var current = (await VerdictHistoryAsync(key))[0].Id;
        await VerdictsAs(Nora).ClearAsync(Release, key, current, Cancellation);
        await RunRdLetTimePassAsync();
    }

    /// <summary>A failed issue is moved to Done again, so it reads Ready to re-test.</summary>
    protected async Task RunRdDoneAgainAsync(string key)
    {
        await VerdictMoveAsync(key, IssueStatusRole.DONE);
        await RunRdLetTimePassAsync();
    }

    /// <summary>
    /// A minute passes (test plan 045 §8): the harness clock stands still, so the checks, the issues' status times, the runs and their results
    /// move back together instead. What was equal stays equal, and what happens next is later.
    /// </summary>
    protected async Task RunRdLetTimePassAsync()
    {
        await VerdictLetTimePassAsync();
        await SqlAsync(
            "UPDATE runbook_run SET started_at = started_at - interval '1 minute', finished_at = finished_at - interval '1 minute'");
        await SqlAsync("UPDATE runbook_run_result SET recorded_at = recorded_at - interval '1 minute'");
    }

    protected async Task RunRdSaveSheetAsync(string key, CaseBody entry)
    {
        var saved = await ManagerPacks.SaveRawAsync(Release, key, entry, Cancellation);
        Assert.That(saved.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"savePackEntry {key} {entry.ToJson()}: {saved.Content}");
    }

    /// <summary>The Manager saves the entry again over the one that stands.</summary>
    protected async Task RunRdRewriteSheetAsync(string key, Guid areaId, CaseBody entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var lockVersion = (await RunRdPackIssueAsync(key, areaId)).Entry?.LockVersion;
        await RunRdSaveSheetAsync(key, entry.With("lockVersion", lockVersion));
    }

    /// <summary>The issue as Nora's pack of part 1 of <paramref name="areaId"/> reads it.</summary>
    protected async Task<PackIssue> RunRdPackIssueAsync(string key, Guid areaId) =>
        (await PackEntryAs(Nora).PackAsync(Release, areaId, 1, Cancellation)).Issues.Single(issue => issue.Key == key);

    /// <summary>The prompt Nora copies for Payments part 1.</summary>
    protected Task<string> RunRdPromptAsync() => new PackPromptClient(Api, Nora.Token).PromptAsync(Release, Payments, 1, Cancellation);

    /// <summary>The release page's marks of these issues, in the order named.</summary>
    protected static IReadOnlyList<RunRdMarked?> RunRdMarks(ReleaseContents contents, params string[] keys)
    {
        ArgumentNullException.ThrowIfNull(contents);
        ArgumentNullException.ThrowIfNull(keys);
        return keys.Select(key => RunRdViews.Marked(Row(contents, key).Run)).ToList();
    }

    /// <summary>
    /// Nine one-line issues <c>a</c> to <c>i</c> in Payments part 1, each carried by a test of its own name, their keys in that order. Run 1
    /// holds a wait on each: <c>b</c>, <c>d</c> and <c>e</c> against a person's Not tested, <c>c</c> and <c>f</c> as a screen failure re-tested
    /// through the API, <c>a</c>, <c>g</c>, <c>h</c> and <c>i</c> as failures.
    /// </summary>
    protected async Task<(Guid RunId, IReadOnlyList<string> Keys)> RunRdNineWaitsAsync()
    {
        string[] names = ["a", "b", "c", "d", "e", "f", "g", "h", "i"];
        RunRdCheck[] checks =
        [
            RunRdCheck.K1, RunRdCheck.K2, RunRdCheck.K3, RunRdCheck.K4, RunRdCheck.K5, RunRdCheck.K6, RunRdCheck.K7, RunRdCheck.K8,
            RunRdCheck.K9,
        ];
        var keys = await PackEntryCutAsync(names.Select(name => $"Refunds {name}").ToArray());
        foreach (var (name, key, check) in names.Zip(keys, checks))
        {
            await RunRdSaveSheetAsync(key, RunRdBodies.Checks(check));
            await RunRdAddTestAsync(name, Payments, $"Test {name}", RunRdBodies.Carry(key, check));
        }

        foreach (var key in new[] { keys[1], keys[3], keys[4] })
        {
            await RunRdRecordAsync(key, "NOT_TESTED", null, "no card");
        }

        foreach (var key in new[] { keys[2], keys[5] })
        {
            await RunRdRecordAsync(key, "FAIL", "SCREEN", "seen");
            await RunRdDoneAgainAsync(key);
        }

        var runId = await RunRdRunAsync(
            NoraAssistant,
            Payments,
            1,
            RunRdSaw.Failed("a"),
            RunRdSaw.Passed("b"),
            RunRdSaw.PassedApi("c"),
            RunRdSaw.Passed("d"),
            RunRdSaw.Passed("e"),
            RunRdSaw.PassedApi("f"),
            RunRdSaw.Failed("g"),
            RunRdSaw.Failed("h"),
            RunRdSaw.Failed("i"));
        return (runId, keys);
    }
}

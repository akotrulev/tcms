using System.Net;
using System.Text;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Runbooks;
using Tcms.IntegrationTests.Acceptance.Sorting;
using Tcms.IntegrationTests.Acceptance.Stacks;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Findings;

/// <summary>
/// The base of Q2's tests (plan 046): TD2's <c>CUT</c> and <c>RUN1</c>, fresh for every test, over plan 045's
/// <see cref="RunStartTest"/>. The cases' <c>Mara</c> is <see cref="StacksWorld.Manager"/>, <c>Milo</c> is
/// <see cref="StacksWorld.Member"/> and <c>Nora</c> the tester, whose assistant starts run 1 and reports the failed test. Every finding is
/// recorded by the test that needs it. The one thing staged by SQL is the uncounted bug's parent, which no operation can set.
/// </summary>
public abstract class LogFindingTest : RunStartTest
{
    protected const string Screenshot = "refund total 512.00 on screen";

    protected const string Log = "POST /refunds 200 512.00";

    private LogFindingShop? shop;
    private RunbookRun? run;
    private RunbookTest? test;

    protected LogFindingShop Shop => shop ?? throw new InvalidOperationException("The cut is not seeded.");

    protected Guid RunId => run?.Id ?? throw new InvalidOperationException("The run is not started.");

    protected Guid TestId => test?.Id ?? throw new InvalidOperationException("The test is not written.");

    protected LogFindingClient MemberFindings => FindingsAs(World.Member);

    protected LogFindingClient ManagerFindings => FindingsAs(World.Manager);

    protected LogFindingClient NoraAssistantFindings => FindingsAs(NoraAssistant);

    [SetUp]
    public async Task SeedTheCutAndTheRunAsync()
    {
        shop = await LogSeedTheIssuesAsync();
        await CutAsync(Release);
        await RunStartSheetAsync(Shop.Story);
        await RunStartSheetAsync(Shop.Bug);
        test = await RunStartRunbookTestAsync(
            "Refund above the limit",
            RunFinBodies.RunbookTest("Refund above the limit", [RunFinBodies.CarryIssue(Shop.Story)]));
        run = await NoraAssistantRuns.StartAsync(Release, LogFindingBodies.Start(Payments), Cancellation);
        var screenshot = await LogDraftAsync(NoraAssistant, "refund-total.png", "image/png", Screenshot);
        await NoraAssistantRuns.ResultAsync(
            Release,
            RunId,
            TestId,
            RunStartBodies.Failed(LogFindingBodies.Observed).With("draftIds", new[] { screenshot }),
            Cancellation);
    }

    protected LogFindingClient FindingsAs(StackActor actor)
    {
        ArgumentNullException.ThrowIfNull(actor);
        return new LogFindingClient(Api, actor.Token, Release);
    }

    protected LogFindingClient FindingsWith(string token) => new(Api, token, Release);

    protected async Task<Guid> LogDraftAsync(StackActor actor, string filename, string contentType, string content)
    {
        ArgumentNullException.ThrowIfNull(actor);
        var draft = await Api.Uploads(actor.Token).DraftAsync(
            World.Project, filename, contentType, Encoding.UTF8.GetBytes(content), Cancellation);
        return draft.Id;
    }

    // ---- recording ----

    /// <summary><c>F1</c>, by the tester's assistant: it cites the failed test and has <c>api.log</c> of its own.</summary>
    protected async Task<Finding> LogRecordF1Async()
    {
        var log = await LogDraftAsync(NoraAssistant, "api.log", "text/plain", Log);
        return await NoraAssistantFindings.RecordAsync(
            RunId, LogFindingBodies.F1(Shop.Story, TestId).With("draftIds", new[] { log }), Cancellation);
    }

    protected Task<Finding> LogRecordF2Async() =>
        NoraAssistantFindings.RecordAsync(RunId, LogFindingBodies.F2(Shop.Story), Cancellation);

    protected Task<Finding> LogRecordF3Async() => NoraAssistantFindings.RecordAsync(RunId, LogFindingBodies.F3(), Cancellation);

    protected Task<Finding> LogRecordF4Async() => MemberFindings.RecordAsync(RunId, LogFindingBodies.F4(Shop.Bug), Cancellation);

    protected async Task<LogFindingFour> LogRecordFourAsync()
    {
        var one = await LogRecordF1Async();
        var two = await LogRecordF2Async();
        var three = await LogRecordF3Async();
        var four = await LogRecordF4Async();
        return new LogFindingFour(one, two, three, four);
    }

    /// <summary>A finding the Member records on run 1.</summary>
    protected Task<Finding> LogRecordAsync(CaseBody report) => MemberFindings.RecordAsync(RunId, report, Cancellation);

    // ---- what stands now ----

    protected Task<long> LogIssueCountAsync() => TrackerRows.IssueCountAsync(World.Company, World.Project, Cancellation);

    protected Task<Issue> LogIssueAsync(string? key) => Api.Issues(World.Member.Token).GetAsync(key!, Cancellation);

    protected async Task<IReadOnlyList<string>> LogCommentsAsync(string key) =>
        (await Api.Issues(World.Member.Token).CommentsAsync(key, Cancellation)).Select(comment => comment.Body).ToList();

    /// <summary>How many verdict rows the company holds, whichever issue they are about.</summary>
    protected async Task<long> LogCheckCountAsync()
    {
        await using var transaction = await CompanyTransaction.BeginAsync(Suite.OwnerConnectionString, World.Company, Cancellation);
        var counted = await transaction.QueryAsync(
            "SELECT count(*) FROM release_check", reader => reader.GetInt64(0), Cancellation);
        return counted[0];
    }

    protected async Task<IReadOnlyList<AuditRow>> LogAuditAsync(string action) =>
        await Access.AuditRowsAsync(World.Company, action, Cancellation);

    /// <summary>How many history rows name the issue.</summary>
    protected async Task<int> LogHistoryCountAsync(string key) =>
        (await new ApplyProbe(Suite.SuperuserConnectionString, World.Company).HistoryAsync(key, Cancellation)).Count;

    /// <summary>These findings, the issues, the comments of <c>FI-12</c>, <c>FI-14</c> and <c>FI-21</c>, the verdicts and the decisions' audit.</summary>
    protected async Task<LogFindingState> LogStateAsync(params Guid[] findingIds)
    {
        ArgumentNullException.ThrowIfNull(findingIds);
        var findings = new List<string?>();
        foreach (var id in findingIds)
        {
            findings.Add((await MemberFindings.GetRawAsync(id, Cancellation)).Content);
        }

        var comments = new List<string>();
        foreach (var key in new[] { Shop.Story, Shop.Bug, Shop.Skipped })
        {
            comments.AddRange((await LogCommentsAsync(key)).Select(body => $"{key}: {body}"));
        }

        var audits = 0;
        foreach (var action in new[] { "release.finding_logged", "release.finding_closed", "release.finding_reopened" })
        {
            audits += (await LogAuditAsync(action)).Count;
        }

        return new LogFindingState(
            string.Join('\n', findings), await LogIssueCountAsync(), string.Join('\n', comments), await LogCheckCountAsync(), audits);
    }

    // ---- sweeps ----

    /// <summary>A log, an update and a close of a finding that is not open, each with the version it reads now.</summary>
    protected async Task<IReadOnlyList<LogFindingAnswer>> LogRefusedThriceAsync(Finding finding, CaseBody report)
    {
        ArgumentNullException.ThrowIfNull(finding);
        var log = await MemberFindings.LogRawAsync(finding.Id, LogFindingBodies.NewBug(finding.RowVersion), Cancellation);
        var update = await MemberFindings.UpdateRawAsync(
            finding.Id, LogFindingBodies.Update(report, finding.RowVersion), Cancellation);
        var close = await MemberFindings.CloseRawAsync(
            finding.Id, LogFindingBodies.Close("CANNOT_REPRODUCE", finding.RowVersion, "Tried again."), Cancellation);
        return [LogFindingAnswer.Of(log), LogFindingAnswer.Of(update), LogFindingAnswer.Of(close)];
    }

    /// <summary>Each finding's <c>returnable</c> and what <c>still fails</c> on it answers.</summary>
    protected async Task<IReadOnlyList<LogFindingReturn>> LogReturnsAsync(params Finding[] findings)
    {
        ArgumentNullException.ThrowIfNull(findings);
        var answers = new List<LogFindingReturn>();
        foreach (var finding in findings)
        {
            var read = await MemberFindings.GetAsync(finding.Id, Cancellation);
            var answer = LogFindingAnswer.Of(
                await MemberFindings.LogRawAsync(finding.Id, LogFindingBodies.StillFails(read.RowVersion), Cancellation));
            answers.Add(new LogFindingReturn(read.Returnable, answer.Status, answer.Type));
        }

        return answers;
    }

    /// <summary>The finding logged as a new bug with <paramref name="body"/>, and the bug as it reads.</summary>
    protected async Task<(Finding Finding, Issue Bug)> LogNewBugAsync(Finding finding, CaseBody body)
    {
        ArgumentNullException.ThrowIfNull(finding);
        var logged = await MemberFindings.LogAsync(finding.Id, body, Cancellation);
        return (logged, await LogIssueAsync(logged.IssueKey));
    }

    /// <summary>The close of an open finding and the reopen of a closed one, as <paramref name="client"/>.</summary>
    protected async Task<LogFindingDecisions> LogDecisionsAsync(LogFindingClient client, Finding open, Finding closed)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(open);
        ArgumentNullException.ThrowIfNull(closed);
        var close = await client.CloseRawAsync(
            open.Id, LogFindingBodies.Close("CANNOT_REPRODUCE", open.RowVersion, "Tried again."), Cancellation);
        var reopen = await client.ReopenRawAsync(closed.Id, closed.RowVersion, Cancellation);
        return new LogFindingDecisions(LogFindingAnswer.Of(close), LogFindingAnswer.Of(reopen));
    }

    // ---- arranging ----

    /// <summary>One open Task of the project for each title, filed by the Manager; their keys.</summary>
    protected async Task<IReadOnlyList<string>> LogFileOpenAsync(params string[] titles)
    {
        ArgumentNullException.ThrowIfNull(titles);
        var keys = new List<string>();
        foreach (var title in titles)
        {
            keys.Add(await FileAsync("Task", title));
        }

        return keys;
    }

    /// <summary>A Task in the other project of the company, filed by the tester, who holds it.</summary>
    protected async Task<string> LogFileElsewhereAsync(string title)
    {
        var issues = Api.Issues(Nora.Token);
        var type = await issues.TypeIdAsync(World.OtherProject, "Task", Cancellation);
        return (await issues.CreateAsync(IssueBodies.New(World.OtherProject, type, title), Cancellation)).Key;
    }

    /// <summary>A token of the tester's whose purpose is set by SQL to one of the product's own AI (test plan 046 §8).</summary>
    protected async Task<string> LogProductAiAsync(string name, string purpose)
    {
        var connected = await Api.Assistants(Nora.Token).ConnectAsync(
            new AssistantInput(name, World.Project), HttpStatusCode.Created, Cancellation);
        await using var transaction = await CompanyTransaction.BeginAsync(Suite.OwnerConnectionString, World.Company, Cancellation);
        var changed = await transaction.ExecuteAsync(
            "UPDATE api_token SET purpose = @purpose WHERE name = @name", Cancellation, ("purpose", purpose), ("name", name));
        await transaction.CommitAsync(Cancellation);
        Assert.That(changed, Is.EqualTo(1), $"the purpose of {name}");
        return connected.Secret;
    }

    /// <summary>The Manager closes the release, passing over every issue that has not passed.</summary>
    protected async Task LogCloseTheReleaseAsync()
    {
        var unpassed = (await ContentsAsync(Release)).Issues
            .Where(issue => issue.TestState != IssueTestState.PASSED)
            .Select(issue => issue.Key)
            .ToArray();
        await RunStartCloseAsync(unpassed);
    }

    /// <summary>The tester's assistant finishes run 1, reporting the bug, which no test of the run carries, as not tested.</summary>
    protected Task<RunbookRun> LogFinishTheRunAsync() =>
        new RunFinClient(Api, NoraAssistant.Token).FinishAsync(
            Release, RunId, RunFinBodies.Finish(issues: [RunFinBodies.Issue(Shop.Bug, "NOT_TESTED", "no data")]), Cancellation);

    /// <summary>The status of the project's workflow that work goes back to.</summary>
    protected async Task<Guid> LogWorkingStatusAsync()
    {
        var workflow = await Api.Workflows(World.Manager.Token).GetAsync(World.Project, Cancellation);
        return workflow.Statuses.Single(status => status.Role == IssueStatusRole.WORKING).Id;
    }

    private async Task<LogFindingShop> LogSeedTheIssuesAsync()
    {
        var accounts = await Seed.FeatureValueAsync(
            World.Company, World.Project, null, "Accounts", "accounts", null, 3, false, Cancellation);
        var epic = await FileAsync("Epic", "Refund approvals");
        var story = await FileAsync("Story", "Refund a card payment", Payments, parentKey: epic);
        var task = await FileAsync("Sub-task", "Refund endpoint", parentKey: story);
        var bug = await FileAsync("Bug", "Split payment refund total is wrong", Payments);
        var uncounted = await FileAsync("Bug", "Refund rounding on partial amounts", Payments);
        await SqlAsync(
            "UPDATE issue SET parent_id = (SELECT id FROM issue WHERE issue_key = @story) WHERE issue_key = @bug",
            ("story", story),
            ("bug", uncounted));
        var receipt = await FileAsync("Story", "Email the receipt", accounts);
        foreach (var key in new[] { story, task, bug, uncounted, receipt })
        {
            await InAsync(key, Backend);
            await DoneAsync(key);
        }

        var slow = await FileAsync("Task", "Payment confirmation is slow");
        var skipped = await FileAsync("Task", "Second approver is skipped for transfers");
        var banner = await FileAsync("Task", "Second approver banner overlaps the total");
        await DoneAsync(banner);
        var export = await FileAsync("Task", "Export payments as CSV");
        return new LogFindingShop(accounts, epic, story, task, bug, uncounted, receipt, slow, skipped, banner, export);
    }
}

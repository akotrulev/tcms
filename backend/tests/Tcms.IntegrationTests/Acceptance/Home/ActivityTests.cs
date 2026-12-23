using System.Globalization;
using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Board;
using Tcms.IntegrationTests.Acceptance.Cut;
using Tcms.IntegrationTests.Acceptance.Findings;
using Tcms.IntegrationTests.Acceptance.Packs;
using Tcms.IntegrationTests.Acceptance.Runbooks;
using Tcms.IntegrationTests.Acceptance.Testing;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Acceptance.Home;

/// <summary>
/// <c>getActivity</c> (plan 049 Q3): in progress (AC14), done and who did it (AC15, AC16), nothing of a project the reader cannot open
/// (AC13) and the same answer through a token (AC25). Every expected value is a literal of TD2's cases.
/// </summary>
public sealed class ActivityTests : ActivityTest
{
    // ---- in progress ----

    [Test, Category("AC14"), Category("TP-041")]
    public async Task Should_ShowOnlyIssuesInWorkingAndInReview_WithAssigneeAndBlockedMark()
    {
        await FileAsync("Still in the backlog");
        var working = await FileAsync(World.Alpha, "Being worked", assignee: Nora);
        var review = await FileAsync("In review");
        var done = await FileAsync("Finished");
        var toDo = await FileAsync("Ready to start");
        await MoveAsync(World.Mara, working, IssueStatusRole.WORKING);
        await MoveAsync(World.Mara, review, IssueStatusRole.IN_REVIEW);
        await MoveAsync(World.Mara, done, IssueStatusRole.DONE);
        await MoveAsync(World.Mara, toDo, IssueStatusRole.TO_DO);
        await Ai.Issues(await AsAsync(World.Mara)).BlockAsync(working, "Waiting on the key", Cancellation);

        var activity = await ActivityOfAsync(Nora);

        Assert.That(activity.Issues.Select(issue => issue.IssueKey), Is.EquivalentTo(new[] { working, review }));
        Assert.That(activity.IssuesTotal, Is.EqualTo(2));
        var worked = activity.Issues.Single(issue => issue.IssueKey == working);
        var reviewed = activity.Issues.Single(issue => issue.IssueKey == review);
        Assert.Multiple(() =>
        {
            Assert.That(worked.Role, Is.EqualTo(HomeIssueRole.WORKING));
            Assert.That(worked.Assignee?.Id, Is.EqualTo(Nora));
            Assert.That(worked.Blocked, Is.True);
            Assert.That(worked.ProjectId, Is.EqualTo(World.Alpha));
            Assert.That(worked.ProjectKey, Is.EqualTo("ALP"));
            Assert.That(reviewed.Role, Is.EqualTo(HomeIssueRole.IN_REVIEW));
            Assert.That(reviewed.Assignee, Is.Null);
            Assert.That(reviewed.Blocked, Is.False);
        });
    }

    [Test, Category("AC14"), Category("AC15"), Category("TP-041"), Category("TP-045")]
    public async Task Should_NameAnIssueByItsSummary_ElseByItsTitle()
    {
        var summarised = await FileAsync(World.Alpha, "PAY refund 3DS edge", summary: "Refunds can be paid out twice");
        var plain = await FileAsync("Card refund fails");
        await MoveAsync(World.Milo, summarised, IssueStatusRole.WORKING);
        await MoveAsync(World.Milo, plain, IssueStatusRole.WORKING);

        var inProgress = await ActivityOfAsync(Nora);
        Minute();
        await MoveAsync(World.Milo, summarised, IssueStatusRole.DONE);
        await MoveAsync(World.Milo, plain, IssueStatusRole.DONE);
        var finished = await ActivityOfAsync(Nora);

        var workedSummarised = inProgress.Issues.Single(issue => issue.IssueKey == summarised);
        var workedPlain = inProgress.Issues.Single(issue => issue.IssueKey == plain);
        Assert.Multiple(() =>
        {
            Assert.That(workedSummarised.Title, Is.EqualTo("PAY refund 3DS edge"));
            Assert.That(workedSummarised.Summary, Is.EqualTo("Refunds can be paid out twice"));
            Assert.That(workedPlain.Title, Is.EqualTo("Card refund fails"));
            Assert.That(workedPlain.Summary, Is.Null);
            Assert.That(DoneIssue(finished, summarised).Title, Is.EqualTo("Refunds can be paid out twice"));
            Assert.That(DoneIssue(finished, plain).Title, Is.EqualTo("Card refund fails"));
        });
    }

    [Test, Category("AC14"), Category("TP-042")]
    public async Task Should_ShowACutUnclosedReleaseWithItsCountsAndProduction_AndNoOtherRelease()
    {
        var web = await StackAsync("Web", "2.4.0");
        var keys = await DoneInReleaseAsync(web, 4);
        await CutAsync(web.Release);
        var shipped = await Seed.StackRowAsync(World.Company, World.Alpha, "Api", 5, null, Cancellation);
        await Seed.ClosedReleaseRowAsync(World.Company, World.Alpha, shipped, "3.0.0", Now, Now, Cancellation);
        await Seed.OpenReleaseRowAsync(World.Company, World.Alpha, shipped, "3.1.0", null, Cancellation);
        var verdicts = new VerdictClient(Ai, await AsAsync(World.Milo));
        await verdicts.RecordAsync(web.Release, keys[0], VerdictBodies.Passed(), Cancellation);
        await verdicts.RecordAsync(web.Release, keys[1], VerdictBodies.Failed("Refund is taken twice"), Cancellation);

        var before = await ActivityOfAsync(Nora);
        var page = await new CutClient(Ai, await AsAsync(Nora)).ContentsAsync(web.Release, Cancellation);
        Minute();
        await new StepClient(Ai, await AsAsync(World.Mara)).MarkAsync(web.Release, StepBodies.Step(keys.Skip(1).ToList()), Cancellation);
        var after = await ActivityOfAsync(Nora);

        Assert.That(before.Releases, Has.Count.EqualTo(1));
        var release = before.Releases[0];
        Assert.Multiple(() =>
        {
            Assert.That(release.ReleaseId, Is.EqualTo(web.Release));
            Assert.That(release.ProjectId, Is.EqualTo(World.Alpha));
            Assert.That(release.ProjectKey, Is.EqualTo("ALP"));
            Assert.That(release.StackName, Is.EqualTo("Web"));
            Assert.That(release.Version, Is.EqualTo("2.4.0"));
            Assert.That(release.Passed, Is.EqualTo(1));
            Assert.That(release.Failed, Is.EqualTo(1));
            Assert.That(release.ToTest, Is.EqualTo(2));
            Assert.That(release.InProduction, Is.False);
            Assert.That(release.Passed, Is.EqualTo(page.Testing.Passed), "the release page");
            Assert.That(release.Failed, Is.EqualTo(page.Testing.Failed), "the release page");
            Assert.That(after.Releases.Select(row => (row.ReleaseId, row.InProduction)), Is.EqualTo(new[] { (web.Release, true) }));
        });
    }

    [Test, Category("AC14"), Category("TP-043")]
    public async Task Should_ShowRunningRunbookRunsWithAreaPartAndStarter()
    {
        var payments = await Seed.FeatureValueAsync(
            World.Company, World.Alpha, null, "Payments", "payments", null, 0, false, Cancellation);
        var web = await StackAsync("Web", "2.4.0");
        var inPayments = await DoneInReleaseAsync(web, "Refunds in Payments", payments);
        var nowhere = await DoneInReleaseAsync(web, "Refunds with no area");
        await CutAsync(web.Release);
        var sheets = new PackEntryClient(Ai, await AsAsync(World.Mara));
        await sheets.SaveAsync(web.Release, inPayments, PackEntryBodies.Entry(RunStartBodies.Sheet), Cancellation);
        await sheets.SaveAsync(web.Release, nowhere, PackEntryBodies.Entry(RunStartBodies.Sheet), Cancellation);
        var noraStarts = new RunStartClient(Ai, await AsAsync(Nora));
        var earlier = await noraStarts.StartAsync(web.Release, RunStartBodies.Start(payments, 1), Cancellation);
        await new RunFinClient(Ai, await AsAsync(Nora)).FinishAsync(web.Release, earlier.Id, RunFinBodies.Finish(), Cancellation);
        Minute();
        var noraStartedAt = Now;
        var running = await noraStarts.StartAsync(web.Release, RunStartBodies.Start(payments, 1), Cancellation);
        Minute();
        var miloStartedAt = Now;
        var miloRun = await new RunStartClient(Ai, await AsAsync(World.Milo))
            .StartAsync(web.Release, RunStartBodies.Start(null, 1), Cancellation);

        var activity = await ActivityOfAsync(Nora);

        Assert.That(activity.Runs.Select(run => run.RunId), Is.EquivalentTo(new[] { running.Id, miloRun.Id }), "not the finished run");
        var noras = activity.Runs.Single(run => run.RunId == running.Id);
        var milos = activity.Runs.Single(run => run.RunId == miloRun.Id);
        Assert.Multiple(() =>
        {
            Assert.That(noras.ReleaseId, Is.EqualTo(web.Release));
            Assert.That(noras.ProjectKey, Is.EqualTo("ALP"));
            Assert.That(noras.AreaName, Is.EqualTo("Payments"));
            Assert.That(noras.Part, Is.EqualTo(1));
            Assert.That(noras.StartedBy.Id, Is.EqualTo(Nora));
            Assert.That(noras.StartedAt, Is.EqualTo(noraStartedAt));
            Assert.That(milos.AreaName, Is.Null);
            Assert.That(milos.Part, Is.EqualTo(1));
            Assert.That(milos.StartedBy.Id, Is.EqualTo(World.Milo));
            Assert.That(milos.StartedAt, Is.EqualTo(miloStartedAt));
        });
    }

    [Test, Category("AC14"), Category("TP-044")]
    public async Task Should_CountQueuedAndRunningAiJobsAndNoOther()
    {
        await SaveAgentAsync(World.Alpha);
        await JobAsync(World.Alpha);
        await JobAsync(World.Alpha);
        await JobAsync(World.Alpha, Due() with { Status = "RUNNING", Attempts = 1, LeaseUntil = Now.AddMinutes(10) });
        await JobAsync(World.Alpha, Due() with { Unattended = false, RequestedBy = Nora });
        await JobAsync(World.Alpha, Due() with { Status = "DONE" });
        await JobAsync(World.Alpha, Due() with { Status = "FAILED" });

        var activity = await ActivityOfAsync(Nora);

        Assert.Multiple(() =>
        {
            Assert.That(activity.AiQueued, Is.EqualTo(2));
            Assert.That(activity.AiRunning, Is.EqualTo(1));
        });
    }

    [Test, Category("AC14"), Category("TP-059")]
    public async Task Should_Serve100IssuesInProgress_AndSayHowManyThereAre()
    {
        await WorkingRowsAsync(101);

        var activity = await ActivityOfAsync(Nora);

        Assert.Multiple(() =>
        {
            Assert.That(activity.Issues, Has.Count.EqualTo(100));
            Assert.That(activity.IssuesTotal, Is.EqualTo(101));
        });
    }

    // ---- done: each kind ----

    [Test, Category("AC15"), Category("TP-045")]
    public async Task Should_ListEachKindOfFinishedWork_NewestFirst_WithWhenAndWho()
    {
        var web = await StackAsync("Web", "2.4.0");
        var issue = await FileAsync("Refund limit");
        var suite = await Seed.SuiteAsync(World.Company, World.Alpha, Cancellation);
        var created = await Ai.Cases(await AsAsync(World.Mara))
            .CreateJsonRawAsync(World.Alpha, CaseBody.NewCase("Refund case", suite), null, Cancellation);
        Expect(created, HttpStatusCode.Created);
        var testCase = ApiClient.Deserialize<TestCase>(created);
        var testRuns = Ai.Runs(await AsAsync(World.Milo));
        var testRun = await testRuns.CreateAsync(
            World.Alpha, RunBodies.OnCases("Regression", testCase.Id), null, HttpStatusCode.Created, Cancellation);
        await testRuns.SetStatusAsync(World.Alpha, testRun.Id, RunBodies.Status("IN_PROGRESS"), HttpStatusCode.OK, Cancellation);
        var execution = (await testRuns.GetAsync(World.Alpha, testRun.Id, HttpStatusCode.OK, Cancellation)).Executions.Single();
        var statuses = await Ai.Projects(await AsAsync(World.Mara)).StatusesAsync(World.Alpha, Cancellation);
        await testRuns.RecordAsync(
            World.Alpha, testRun.Id, execution.Id, ResultBodies.Verdict(statuses.Single(status => status.Name == "Passed").Id), null,
            HttpStatusCode.OK, Cancellation);

        Minute();
        var issueDoneAt = Now;
        await MoveAsync(Nora, issue, IssueStatusRole.DONE);
        await PlaceAsync(issue, web);
        Minute();
        var cutAt = Now;
        await CutAsync(web.Release);
        await new PackEntryClient(Ai, await AsAsync(World.Mara))
            .SaveAsync(web.Release, issue, PackEntryBodies.Entry(RunStartBodies.Sheet), Cancellation);
        var runbook = await new RunStartClient(Ai, await AsAsync(Nora))
            .StartAsync(web.Release, RunStartBodies.Start(null, 1), Cancellation);
        var finding = await new LogFindingClient(Ai, await AsAsync(World.Milo), web.Release)
            .RecordAsync(runbook.Id, LogFindingBodies.F3(), Cancellation);
        Minute();
        var runbookAt = Now;
        await new RunFinClient(Ai, await AsAsync(Nora)).FinishAsync(web.Release, runbook.Id, RunFinBodies.Finish(), Cancellation);
        Minute();
        var testRunAt = Now;
        await Ai.Runs(await AsAsync(World.Milo))
            .SetStatusAsync(World.Alpha, testRun.Id, RunBodies.Status("COMPLETED"), HttpStatusCode.OK, Cancellation);
        Minute();
        var findingAt = Now;
        await new LogFindingClient(Ai, await AsAsync(World.Milo), web.Release)
            .LogAsync(finding.Id, LogFindingBodies.NewBug(finding.RowVersion), Cancellation);
        Minute();
        var closedAt = Now;
        var steps = new StepClient(Ai, await AsAsync(World.Mara));
        await steps.MarkAsync(web.Release, StepBodies.Step([issue]), Cancellation);
        await steps.SmokeAsync(web.Release, StepBodies.Smoke("PASS"), Cancellation);
        await steps.CloseAsync(web.Release, StepBodies.Step([issue]), Cancellation);

        var activity = await ActivityOfAsync(Nora);

        Assert.That(
            activity.Done.Select(item => (item.Kind, item.At, item.By.Kind, item.By.User?.Id)),
            Is.EqualTo(new[]
            {
                (DoneKind.RELEASE_CLOSED, closedAt, HomeActorKind.PERSON, (Guid?)World.Mara),
                (DoneKind.FINDING_LOGGED, findingAt, HomeActorKind.PERSON, (Guid?)World.Milo),
                (DoneKind.TEST_RUN, testRunAt, HomeActorKind.PERSON, (Guid?)World.Milo),
                (DoneKind.RUNBOOK_RUN, runbookAt, HomeActorKind.PERSON, (Guid?)Nora),
                (DoneKind.RELEASE_CUT, cutAt, HomeActorKind.PERSON, (Guid?)World.Mara),
                (DoneKind.ISSUE_DONE, issueDoneAt, HomeActorKind.PERSON, (Guid?)Nora),
            }));
        Assert.Multiple(() =>
        {
            Assert.That(activity.DoneTotal, Is.EqualTo(6));
            Assert.That(activity.Done.Select(item => item.ProjectId), Is.All.EqualTo(World.Alpha));
            Assert.That(activity.Done.Select(item => item.ProjectKey), Is.All.EqualTo("ALP"));
            Assert.That(activity.Done[0].ReleaseId, Is.EqualTo(web.Release), "closed");
            Assert.That(activity.Done[1].FindingId, Is.EqualTo(finding.Id));
            Assert.That(activity.Done[2].TestRunId, Is.EqualTo(testRun.Id));
            Assert.That(activity.Done[3].RunId, Is.EqualTo(runbook.Id));
            Assert.That(activity.Done[4].ReleaseId, Is.EqualTo(web.Release), "cut");
            Assert.That(activity.Done[5].IssueKey, Is.EqualTo(issue));
        });
    }

    // ---- done: who did it ----

    [Test, Category("AC15"), Category("TP-046")]
    public async Task Should_SayAPerson_When_ASessionOrAPersonalTokenFinishesAnIssue()
    {
        var bySession = await FileAsync("By a session");
        var byToken = await FileAsync("By a personal token");
        var personal = await PersonalTokenAsync(Nora);
        Minute();
        await MoveAsync(World.Milo, bySession, IssueStatusRole.DONE);
        Minute();
        await MoveWithAsync(personal, byToken, IssueStatusRole.DONE);

        var activity = await ActivityOfAsync(Nora);

        AssertBy(DoneIssue(activity, bySession), HomeActorKind.PERSON, World.Milo);
        AssertBy(DoneIssue(activity, byToken), HomeActorKind.PERSON, Nora);
    }

    [Test, Category("AC15"), Category("TP-047")]
    public async Task Should_SayAnAssistantWithItsPerson_When_TheInAppOrAnOutsideAssistantFinishesAnIssue()
    {
        var byOutside = await FileAsync("By an outside assistant");
        var byInApp = await FileAsync("By the in-app assistant");
        var outside = (await AssistantAsync(Nora, World.Alpha)).Secret;
        Minute();
        await MoveWithAsync(outside, byOutside, IssueStatusRole.DONE);
        Minute();
        var inApp = (await OpenSessionAsync(Nora, World.Alpha)).Token;
        await MoveWithAsync(inApp, byInApp, IssueStatusRole.DONE);

        var activity = await ActivityOfAsync(Nora);

        AssertBy(DoneIssue(activity, byOutside), HomeActorKind.ASSISTANT, Nora);
        AssertBy(DoneIssue(activity, byInApp), HomeActorKind.ASSISTANT, Nora);
    }

    [Test, Category("AC15"), Category("TP-048")]
    public async Task Should_SayTheServerAgent_When_ItsCredentialFinishesAnIssue()
    {
        var issue = await FileAsync("By the server agent");
        var agent = await AgentCredentialAsync();
        Minute();
        await MoveWithAsync(agent, issue, IssueStatusRole.DONE);

        var activity = await ActivityOfAsync(Nora);

        AssertBy(DoneIssue(activity, issue), HomeActorKind.SERVER_AGENT, ServerAgentUser);
    }

    [Test, Category("AC15"), Category("TP-049")]
    public async Task Should_SayAPullRequestAndNoUser_When_AMergedDeliveryFinishesAnIssue()
    {
        var issue = await FileAsync("By a pull request");
        var hook = await ConnectRepositoryAsync();
        await MoveAsync(World.Milo, issue, IssueStatusRole.WORKING);
        Minute();
        await MergeAsync(hook, 1, issue);

        var item = DoneIssue(await ActivityOfAsync(Nora), issue);

        Assert.Multiple(() =>
        {
            Assert.That(item.By.Kind, Is.EqualTo(HomeActorKind.PULL_REQUEST));
            Assert.That(item.By.User, Is.Null);
        });
    }

    [Test, Category("AC15"), Category("TP-050")]
    public async Task Should_SayCi_When_ACiCredentialFinishesAnIssue()
    {
        var issue = await FileAsync("By CI");
        var ci = await CiTokenAsync(World.Alpha);
        Minute();
        await MoveWithAsync(ci, issue, IssueStatusRole.DONE);

        var item = DoneIssue(await ActivityOfAsync(Nora), issue);

        Assert.That(item.By.Kind, Is.EqualTo(HomeActorKind.CI));
    }

    // ---- done: the period and what counts ----

    [TestCase("1d", "2027-01-20T00:00:00Z", new[] { 6 }), Category("AC15"), Category("TP-051")]
    [TestCase("7d", "2027-01-14T00:00:00Z", new[] { 6, 5, 4 })]
    [TestCase(null, "2027-01-14T00:00:00Z", new[] { 6, 5, 4 })]
    [TestCase("30d", "2026-12-22T00:00:00Z", new[] { 6, 5, 4, 3, 2 })]
    public async Task Should_StartThePeriodAt0000Utc(string? since, string from, int[] listed)
    {
        ArgumentNullException.ThrowIfNull(listed);
        var keys = await FinishedAtAsync(
            Utc(2026, 12, 21, 23, 59, 59),
            Utc(2026, 12, 22),
            Utc(2027, 1, 13, 23, 59, 59),
            Utc(2027, 1, 14),
            Utc(2027, 1, 19, 23, 59, 59),
            Utc(2027, 1, 20));

        At(Utc(2027, 1, 20, 9));
        var activity = await ActivityOfAsync(Nora, since);

        Assert.That(activity.Done.Select(item => item.IssueKey), Is.EqualTo(listed.Select(number => keys[number - 1])));
        Assert.Multiple(() =>
        {
            Assert.That(activity.DoneTotal, Is.EqualTo(listed.Length));
            Assert.That(activity.From, Is.EqualTo(DateTimeOffset.Parse(from, CultureInfo.InvariantCulture)));
            Assert.That(activity.To, Is.EqualTo(Utc(2027, 1, 20, 9)));
        });
    }

    [Test, Category("AC15"), Category("TP-052")]
    public async Task Should_LeaveOutAnEpicAReopenedAWontDoAndADeletedIssue()
    {
        var wontDo = await new BoardStage(
                Ai,
                Seed,
                new BoardProbe(Suite.OwnerConnectionString),
                TrackerRows,
                new StackProbe(Suite.OwnerConnectionString),
                World.Company,
                new BoardPeople(World.Mara, await AsAsync(World.Mara), World.Milo, Nora),
                Now,
                Cancellation)
            .AddWontDoAsync(new BoardProject(World.Alpha, "ALP", new Dictionary<string, BoardStack>(), null, null));
        var epic = await FileAsync(World.Alpha, "An epic", "Epic");
        var reopened = await FileAsync("Moved back");
        var declined = await FileAsync("Won't do");
        var deleted = await FileAsync("Deleted");
        var finished = await FileAsync("Finished");
        Minute();
        await MoveAsync(World.Milo, epic, IssueStatusRole.DONE);
        await MoveAsync(World.Milo, reopened, IssueStatusRole.DONE);
        await Ai.Issues(await AsAsync(World.Milo)).TransitionAsync(declined, wontDo, Cancellation);
        await MoveAsync(World.Milo, deleted, IssueStatusRole.DONE);
        await MoveAsync(World.Milo, finished, IssueStatusRole.DONE);
        Minute();
        await MoveAsync(World.Milo, reopened, IssueStatusRole.WORKING);
        Expect(await Ai.Issues(await AsAsync(World.Mara)).DeleteRawAsync(deleted, Cancellation), HttpStatusCode.NoContent);

        var activity = await ActivityOfAsync(Nora);

        Assert.That(activity.Done.Select(item => item.IssueKey), Is.EqualTo(new[] { finished }));
        Assert.That(activity.DoneTotal, Is.EqualTo(1));
    }

    [Test, Category("AC15"), Category("TP-053")]
    public async Task Should_CountTheFinishedAiJobsOfThePeriodPerProjectAndKind()
    {
        await FinishedJobAsync(World.Alpha, "story.refine", "DONE", Utc(2026, 11, 1, 9));
        await FinishedJobAsync(World.Alpha, "story.refine", "DONE", Utc(2026, 12, 16, 9));
        At(Utc(2026, 12, 23, 9));
        var today = Utc(2026, 12, 23, 8);
        await FinishedJobAsync(World.Alpha, "story.refine", "DONE", today);
        await FinishedJobAsync(World.Alpha, "story.refine", "DONE", today);
        await FinishedJobAsync(World.Alpha, "issue.sort", "DONE", today);
        await FinishedJobAsync(World.Alpha, "story.refine", "FAILED", today);
        await FinishedJobAsync(World.Alpha, "issue.sort", "CANCELLED", today);

        var week = await ActivityOfAsync(Nora, "7d");
        var month = await ActivityOfAsync(Nora, "30d");

        Assert.Multiple(() =>
        {
            Assert.That(week.From, Is.EqualTo(Utc(2026, 12, 17)));
            Assert.That(
                week.AiWork.Select(line => (line.ProjectId, line.ProjectKey, line.JobKind, line.Count)),
                Is.EquivalentTo(new[] { (World.Alpha, "ALP", "story.refine", 2), (World.Alpha, "ALP", "issue.sort", 1) }));
            Assert.That(
                month.AiWork.Select(line => (line.ProjectId, line.ProjectKey, line.JobKind, line.Count)),
                Is.EquivalentTo(new[] { (World.Alpha, "ALP", "story.refine", 3), (World.Alpha, "ALP", "issue.sort", 1) }));
        });
    }

    [Category("AC15"), Category("TP-058")]
    [TestCase("2d")]
    [TestCase("7D")]
    [TestCase("week")]
    public async Task Should_Refuse_APeriodThatIsNotOneOfTheThree(string since)
    {
        var response = await (await ActivityClientOfAsync(Nora)).GetRawAsync(null, since, Cancellation);

        AreaRefusal.AssertInvalid(response, "since");
    }

    // ---- with AI, without the audit trail ----

    [Test, Category("AC16"), Category("TP-054")]
    public async Task Should_SayWithAi_When_AiEverChangedAFinishedIssue_WhoeverFinishedIt()
    {
        var assisted = await FileAsync("Commented by an assistant, merged");
        var sorted = await FileAsync("Touched by the server agent, finished by a person");
        var people = await FileAsync("A person and a pull request");
        var automatic = await FileAsync("CI and a person");
        var hook = await ConnectRepositoryAsync();
        var outside = (await AssistantAsync(Nora, World.Alpha)).Secret;
        var agent = await AgentCredentialAsync();
        var ci = await CiTokenAsync(World.Alpha);
        Minute();
        await CommentWithAsync(outside, assisted);
        Minute();
        await CommentWithAsync(agent, sorted);
        Minute();
        await CommentWithAsync(await AsAsync(World.Milo), people);
        await CommentWithAsync(ci, automatic);
        await MoveAsync(World.Milo, assisted, IssueStatusRole.WORKING);
        await MoveAsync(World.Milo, people, IssueStatusRole.WORKING);
        Minute();
        await MergeAsync(hook, 1, assisted);
        await MergeAsync(hook, 2, people);
        Minute();
        await MoveAsync(World.Milo, sorted, IssueStatusRole.DONE);
        await MoveAsync(World.Milo, automatic, IssueStatusRole.DONE);

        var activity = await ActivityOfAsync(Nora);

        Assert.Multiple(() =>
        {
            Assert.That(DoneIssue(activity, assisted).WithAi, Is.True, "an assistant commented, a pull request finished it");
            Assert.That(DoneIssue(activity, sorted).WithAi, Is.True, "the server agent changed it, Milo finished it");
            Assert.That(DoneIssue(activity, people).WithAi, Is.False, "Milo and a pull request");
            Assert.That(DoneIssue(activity, automatic).WithAi, Is.False, "CI and Milo");
        });
    }

    [Test, Category("AC16"), Category("TP-055")]
    public async Task Should_GiveAMemberTheWorkWithoutTheAuditTrail_AndNoSettingsPeopleOrTokenLine()
    {
        var issue = await FileAsync("Refund limit");
        Minute();
        await MoveAsync(World.Milo, issue, IssueStatusRole.DONE);
        Minute();
        var mara = await AsAsync(World.Mara);
        Expect(
            await Ai.Projects(mara).SaveSettingsRawAsync(World.Alpha, CutBodies.SettingsWithLimit(8), Cancellation), HttpStatusCode.OK);
        var grants = Ai.RoleAssignments(mara);
        var grant = await grants.GrantAsync(
            new RoleAssignmentInput(projectId: World.Alpha, roleId: RoleIds.Member, teamId: null, userId: World.Nina),
            HttpStatusCode.Created,
            Cancellation);
        Expect(await grants.RevokeRawAsync(grant.Id, Cancellation), HttpStatusCode.NoContent);
        var miloAssistant = await AssistantAsync(World.Milo, World.Alpha);
        Expect(
            await Ai.Assistants(await AsAsync(World.Milo)).RevokeRawAsync(miloAssistant.Assistant.Id, Cancellation),
            HttpStatusCode.NoContent);

        var activity = await ActivityOfAsync(Nora);
        var trail = await Ai.AuditEvents(await AsAsync(Nora))
            .ProjectTrailRawAsync(World.Alpha, AuditTrailQuery.None, Cancellation);
        var managersTrail = await Ai.AuditEvents(mara).ProjectTrailRawAsync(World.Alpha, AuditTrailQuery.None, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(
                activity.Done.Select(item => (item.Kind, item.IssueKey)),
                Is.EqualTo(new[] { (DoneKind.ISSUE_DONE, (string?)issue) }));
            Assert.That(activity.DoneTotal, Is.EqualTo(1));
            Expect(trail, HttpStatusCode.Forbidden);
            Expect(managersTrail, HttpStatusCode.OK);
        });
    }

    // ---- what the reader may not see ----

    [Test, Category("AC13"), Category("TP-056")]
    public async Task Should_ShowNothingOfAnUngrantedArchivedOrForeignProject()
    {
        var archived = await Seed.TrackerProjectAsync(World.Company, "ARC", "Archived Payments", Cancellation);
        await Seed.ProjectGrantAsync(World.Company, RoleIds.Manager, World.Mara, archived, Cancellation);
        await Seed.ProjectGrantAsync(World.Company, RoleIds.Member, Nora, archived, Cancellation);
        var alpha = await SeedEverythingAsync(World.Alpha, "Alpha digest.");
        await SeedEverythingAsync(World.Beta, "Beta digest.");
        await SeedEverythingAsync(archived, "Archived digest.");
        await SeedEverythingAsync(World.UmbraProject, "Umbra digest.");
        await ArchiveProjectAsync(archived);

        var activity = await ActivityOfAsync(Nora);
        var reader = await ActivityClientOfAsync(Nora);
        var beta = await reader.GetRawAsync(World.Beta, null, Cancellation);
        var gone = await reader.GetRawAsync(archived, null, Cancellation);
        var foreign = await reader.GetRawAsync(World.UmbraProject, null, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(activity.Issues.Select(issue => issue.IssueKey), Is.EqualTo(new[] { alpha.Working }));
            Assert.That(activity.IssuesTotal, Is.EqualTo(1));
            Assert.That(activity.Releases.Select(release => release.ReleaseId), Is.EqualTo(new[] { alpha.Release }));
            Assert.That(activity.Runs.Select(run => run.RunId), Is.EqualTo(new[] { alpha.Run }));
            Assert.That(activity.AiRunning, Is.EqualTo(1));
            Assert.That(activity.Done.Select(item => item.IssueKey), Does.Contain(alpha.Done));
            Assert.That(activity.Done.Select(item => item.ProjectId), Is.All.EqualTo(World.Alpha));
            Assert.That(
                activity.AiWork.Select(line => (line.ProjectId, line.JobKind, line.Count)),
                Is.EqualTo(new[] { (World.Alpha, "story.refine", 1) }));
            Assert.That(
                activity.Digests.Select(digest => (digest.ProjectId, digest.Body)),
                Is.EqualTo(new[] { (World.Alpha, "Alpha digest.") }));
        });
        AreaRefusal.AssertProblem(beta, HttpStatusCode.NotFound, "about:blank");
        AreaRefusal.AssertProblem(gone, HttpStatusCode.NotFound, "about:blank");
        AreaRefusal.AssertProblem(foreign, HttpStatusCode.NotFound, "about:blank");
    }

    [Test, Category("AC13"), Category("TP-056")]
    public async Task Should_ShowNothingAtAll_When_TheReaderHoldsNoProject()
    {
        await SeedEverythingAsync(World.Alpha, "Alpha digest.");

        var activity = await ActivityOfAsync(World.Nina);

        Assert.Multiple(() => AssertNothing(activity));
    }

    [Test, Category("AC25"), Category("TP-057")]
    public async Task Should_ReadThroughATokenWhatItsPersonReads_AndNothingOnceTheProjectIsArchived()
    {
        var seeded = await SeedEverythingAsync(World.Alpha, "Alpha digest.");
        var token = (await AssistantAsync(Nora, World.Alpha)).Secret;

        var person = await ActivityClientOfAsync(Nora);
        var assistant = new ActivityClient(Ai, token);

        var bySession = await person.GetRawAsync(null, null, Cancellation);
        var byToken = await assistant.GetRawAsync(null, null, Cancellation);
        await ArchiveProjectAsync(World.Alpha);
        var afterwards = await assistant.GetAsync(null, null, Cancellation);

        Expect(bySession, HttpStatusCode.OK);
        Expect(byToken, HttpStatusCode.OK);
        Assert.That(
            ApiClient.Deserialize<HomeActivity>(bySession).Issues.Select(issue => issue.IssueKey),
            Is.EqualTo(new[] { seeded.Working }),
            "the person's read is not empty");
        Assert.That(byToken.Content, Is.EqualTo(bySession.Content));
        Assert.Multiple(() => AssertNothing(afterwards));
    }

    // ---- asserting ----

    private static void AssertBy(DoneItem item, HomeActorKind kind, Guid user)
    {
        Assert.Multiple(() =>
        {
            Assert.That(item.By.Kind, Is.EqualTo(kind), item.IssueKey);
            Assert.That(item.By.User?.Id, Is.EqualTo(user), item.IssueKey);
        });
    }

    private static void AssertNothing(HomeActivity activity)
    {
        Assert.That(activity.Issues, Is.Empty);
        Assert.That(activity.IssuesTotal, Is.Zero);
        Assert.That(activity.Releases, Is.Empty);
        Assert.That(activity.Runs, Is.Empty);
        Assert.That(activity.AiQueued, Is.Zero);
        Assert.That(activity.AiRunning, Is.Zero);
        Assert.That(activity.Done, Is.Empty);
        Assert.That(activity.DoneTotal, Is.Zero);
        Assert.That(activity.AiWork, Is.Empty);
        Assert.That(activity.Digests, Is.Empty);
    }
}

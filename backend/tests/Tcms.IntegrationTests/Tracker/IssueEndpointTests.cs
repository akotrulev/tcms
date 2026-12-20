using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Tracker;

/// <summary>
/// <c>/issues</c>: creating, reading, editing and deleting. Ports the Java <c>tracker.IssueEndpointTest</c> (plan 030 Q1).
/// </summary>
/// <remarks>
/// <para>The project renames its first status to <c>Icebox</c>: a service that finds the opening status by the word "New" is green
/// against every default project and wrong for the ones that used the configurability.</para>
/// <para>Type ids are read from the database, not from <c>GET /projects/{id}/workflow</c>, so every test here reaches only the
/// operations of plan 030's task B2. Three cases are added: the two events a create records, and the anonymous <c>401</c>s.</para>
/// </remarks>
[TestFixture]
public sealed class IssueEndpointTests : ApiTest
{
    private Guid company;
    private Guid project;
    private Guid umbra;
    private Guid umbraProject;
    private Guid memberId;
    private Guid noGrantId;
    private string lead = string.Empty;
    private string member = string.Empty;
    private string noGrant = string.Empty;
    private Guid epic;
    private Guid story;
    private Guid task;
    private Guid subTask;
    private Guid bug;

    [SetUp]
    public async Task SeedTheProjects()
    {
        company = await Seed.TrackerCompanyAsync(Cancellation);
        project = await Seed.TrackerProjectAsync(company, "ISSA", "Issue Project", Cancellation);
        umbra = await Seed.TrackerCompanyAsync(Cancellation);
        umbraProject = await Seed.TrackerProjectAsync(umbra, "ISSU", "Umbra Project", Cancellation);
        var leadId = await Seed.TrackerMemberAsync(company, "Leonora Lead", RoleIds.Manager, [project], Cancellation);
        memberId = await Seed.TrackerMemberAsync(company, "M. Member", RoleIds.Member, [project], Cancellation); // 034: was Viewer. A Member, who now files too: no project role lacks issue:write.
        noGrantId = await Seed.TrackerMemberAsync(company, "N. Grant", Cancellation);
        await Seed.RenameIssueStatusAsync(company, project, "New", "Icebox", Cancellation);
        lead = await IssuedSessionAsync(leadId, company);
        member = await IssuedSessionAsync(memberId, company);
        noGrant = await IssuedSessionAsync(noGrantId, company);
        epic = await TrackerRows.TypeIdAsync(company, project, "Epic", Cancellation);
        story = await TrackerRows.TypeIdAsync(company, project, "Story", Cancellation);
        task = await TrackerRows.TypeIdAsync(company, project, "Task", Cancellation);
        subTask = await TrackerRows.TypeIdAsync(company, project, "Sub-task", Cancellation);
        bug = await TrackerRows.TypeIdAsync(company, project, "Bug", Cancellation);
    }

    [Test]
    public async Task Should_EnterTheFirstStatusByPosition_When_ThatStatusHasBeenRenamed()
    {
        var created = await Api.Issues(lead).CreateAsync(IssueBodies.New(project, story, "Sign in with a passkey"), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(created.Status.Name, Is.EqualTo("Icebox"));
            Assert.That(created.Status.Kind, Is.EqualTo(IssueStatusKind.NOT_STARTED));
            Assert.That(created.Status.Position, Is.Zero);
        });
    }

    [Test]
    public async Task Should_AllocateTheNextNumberOfTheProjectsCounter_When_ASecondIssueIsCreated()
    {
        var first = await Api.Issues(lead).CreateAsync(IssueBodies.New(project, story, "First"), Cancellation);

        var second = await Api.Issues(lead).CreateAsync(IssueBodies.New(project, story, "Second"), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(first.Key, Does.StartWith("ISSA-"));
            Assert.That(second.Key, Is.Not.EqualTo(first.Key));
            Assert.That(second.Seq, Is.EqualTo(first.Seq + 1));
        });
    }

    [Test]
    public async Task Should_RefuseASubTask_When_ItHasNoParent()
    {
        var response = await Api.Issues(lead).CreateRawAsync(IssueBodies.New(project, subTask, "Orphan"), null, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(response.Content, Does.Contain("needs a story-level parent"));
        });
    }

    [Test]
    public async Task Should_AcceptASubTask_When_ItsParentIsAStoryLevelTask()
    {
        var parent = await Api.Issues(lead).CreateAsync(IssueBodies.New(project, task, "Update the runbook"), Cancellation);

        var child = await Api.Issues(lead).CreateAsync(
            IssueBodies.New(project, subTask, "Draft it").With("parentKey", parent.Key), Cancellation);

        Assert.That(child.ParentKey, Is.EqualTo(parent.Key));
    }

    [Test]
    public async Task Should_RefuseASubTask_When_ItsParentIsAnEpic()
    {
        var parent = await Api.Issues(lead).CreateAsync(IssueBodies.New(project, epic, "Authentication"), Cancellation);

        var response = await Api.Issues(lead).CreateRawAsync(
            IssueBodies.New(project, subTask, "Straight under the epic").With("parentKey", parent.Key), null, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(response.Content, Does.Contain("one level above"));
        });
    }

    [Test]
    public async Task Should_CarryTheStoryOnTheEpicAndTheEpicOnTheStory_When_AStoryIsFiledUnderAnEpic()
    {
        var parent = await Api.Issues(lead).CreateAsync(IssueBodies.New(project, epic, "Authentication"), Cancellation);
        var child = await Api.Issues(lead).CreateAsync(
            IssueBodies.New(project, story, "Passkeys").With("parentKey", parent.Key), Cancellation);

        var epicRead = await Api.Issues(lead).GetAsync(parent.Key, Cancellation);
        var storyRead = await Api.Issues(lead).GetAsync(child.Key, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(epicRead.Children.Select(issue => issue.Key), Is.EqualTo(new[] { child.Key }));
            Assert.That(storyRead.EpicKey, Is.EqualTo(parent.Key));
            Assert.That(storyRead.EpicTitle, Is.EqualTo("Authentication"));
        });
    }

    [Test]
    public async Task Should_OfferTheSameTransitions_When_AnEpicAndAStoryShareTheFirstStatus()
    {
        var anEpic = await Api.Issues(lead).CreateAsync(IssueBodies.New(project, epic, "Authentication"), Cancellation);
        var aStory = await Api.Issues(lead).CreateAsync(IssueBodies.New(project, story, "Passkeys"), Cancellation);

        var epicMoves = (await Api.Issues(lead).GetAsync(anEpic.Key, Cancellation)).AllowedTransitions.Select(status => status.Name).ToList();
        var storyMoves = (await Api.Issues(lead).GetAsync(aStory.Key, Cancellation)).AllowedTransitions.Select(status => status.Name).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(epicMoves, Is.Not.Empty);
            Assert.That(epicMoves, Is.EqualTo(storyMoves));
        });
    }

    [Test]
    public async Task Should_ReplayWithoutBurningANumber_When_TheIdempotencyKeyRepeats()
    {
        var body = IssueBodies.New(project, story, "Only once");

        var first = await Api.Issues(lead).CreateRawAsync(body, "one-intent", Cancellation);
        var replay = await Api.Issues(lead).CreateRawAsync(body, "one-intent", Cancellation);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.Created), first.Content);
            Assert.That(replay.StatusCode, Is.EqualTo(HttpStatusCode.OK), replay.Content);
        });
        var created = ApiClient.Deserialize<Issue>(first);
        var next = await Api.Issues(lead).CreateAsync(IssueBodies.New(project, story, "The next one"), Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.Deserialize<Issue>(replay).Key, Is.EqualTo(created.Key));
            Assert.That(next.Seq, Is.EqualTo(created.Seq + 1), "the replay spent no number");
        });
    }

    [Test]
    public async Task Should_RecordTheAssignmentOnceAndTheIssuesChange_When_AnAssignedCreateIsReplayed()
    {
        var body = IssueBodies.New(project, story, "Retry budget").With("assigneeId", memberId);

        var first = await Api.Issues(lead).CreateRawAsync(body, "assign-once", Cancellation);
        var replay = await Api.Issues(lead).CreateRawAsync(body, "assign-once", Cancellation);

        Assert.That(
            new[] { first.StatusCode, replay.StatusCode }, Is.EqualTo(new[] { HttpStatusCode.Created, HttpStatusCode.OK }), first.Content);
        var key = ApiClient.Deserialize<Issue>(first).Key;
        var issueId = await TrackerRows.IssueIdAsync(company, key, Cancellation);
        var assignments = await TrackerRows.AssignmentsAsync(company, Cancellation);
        var changes = await TrackerRows.IssuesChangedCountAsync(company, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(assignments, Is.EqualTo(new[] { new RecordedAssignment("issue", issueId, issueId, "Retry budget", project, memberId) }));
            Assert.That(changes, Is.Positive);
        });
    }

    [Test]
    public async Task Should_LeaveTheOtherFieldsAlone_When_APatchNamesOneField()
    {
        var created = await Api.Issues(lead).CreateAsync(IssueBodies.New(project, story, "Original").With("estimateHours", 6.0), Cancellation);

        var patched = await Api.Issues(lead).UpdateAsync(created.Key, new CaseBody().With("title", "Renamed"), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(patched.Title, Is.EqualTo("Renamed"));
            Assert.That(patched.EstimateHours, Is.EqualTo(6.0));
        });
    }

    [Test]
    public async Task Should_ClearAField_When_APatchSendsItAsNull()
    {
        var created = await Api.Issues(lead).CreateAsync(IssueBodies.New(project, story, "Original").With("estimateHours", 6.0), Cancellation);

        var patched = await Api.Issues(lead).UpdateAsync(created.Key, new CaseBody().With("estimateHours", null), Cancellation);

        Assert.That(patched.EstimateHours, Is.Null);
    }

    [Test]
    public async Task Should_RefuseTheDelete_When_AnEpicStillHoldsStories()
    {
        var parent = await Api.Issues(lead).CreateAsync(IssueBodies.New(project, epic, "Authentication"), Cancellation);
        await Api.Issues(lead).CreateAsync(IssueBodies.New(project, story, "Passkeys").With("parentKey", parent.Key), Cancellation);

        var response = await Api.Issues(lead).DeleteRawAsync(parent.Key, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
            Assert.That(response.Content, Does.Contain("Move or delete them first"));
        });
    }

    [Test]
    public async Task Should_BeGoneFromTheListAndItsOwnUrl_When_AnIssueIsDeleted()
    {
        var created = await Api.Issues(lead).CreateAsync(IssueBodies.New(project, story, "Mistake"), Cancellation);

        var deleted = await Api.Issues(lead).DeleteRawAsync(created.Key, Cancellation);

        Assert.That(deleted.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), deleted.Content);
        var listed = await Api.Issues(lead).ListAsync(project, Cancellation);
        var read = await Api.Issues(lead).GetRawAsync(created.Key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(listed, Is.Empty);
            Assert.That(read.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), read.Content);
        });
    }

    [Test]
    public async Task Should_ReadTheWorkTableAndCreate_When_TheCallerIsAMember()
    {
        await Api.Issues(lead).CreateAsync(IssueBodies.New(project, story, "Something to look at"), Cancellation);

        var listed = await Api.Issues(member).ListAsync(project, Cancellation);
        var created = await Api.Issues(member).CreateRawAsync(IssueBodies.New(project, story, "Filed by a Member"), null, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(listed, Has.Count.EqualTo(1));
            Assert.That(created.StatusCode, Is.EqualTo(HttpStatusCode.Created), created.Content);
        });
    }

    [Test]
    public async Task Should_Answer404_When_TheCallerCannotSeeTheProject()
    {
        var ungranted = await Api.Issues(noGrant).ListRawAsync(project, Cancellation);
        var otherCompanys = await Api.Issues(lead).ListRawAsync(umbraProject, Cancellation);
        var unknown = await Api.Issues(lead).ListRawAsync(Ids.NewId(), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(ungranted.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), ungranted.Content);
            Assert.That(otherCompanys.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), otherCompanys.Content);
            Assert.That(unknown.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), unknown.Content);
        });
    }

    [Test]
    public async Task Should_Answer404_When_AMemberWithoutAGrantReadsAnIssueByItsKey()
    {
        var mine = await Api.Issues(lead).CreateAsync(IssueBodies.New(project, story, "Mine"), Cancellation);

        var response = await Api.Issues(noGrant).GetRawAsync(mine.Key, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
    }

    [Test]
    public async Task Should_NarrowByLevel_When_TwoTypesShareOne()
    {
        var parent = await Api.Issues(lead).CreateAsync(IssueBodies.New(project, epic, "Authentication"), Cancellation);
        await Api.Issues(lead).CreateAsync(IssueBodies.New(project, story, "Passkeys").With("parentKey", parent.Key), Cancellation);
        await Api.Issues(lead).CreateAsync(IssueBodies.New(project, bug, "Sign-in loops"), Cancellation);

        var stories = await Api.Issues(lead).ListAsync(project, Cancellation, ("level", "STORY"));
        var epics = await Api.Issues(lead).ListAsync(project, Cancellation, ("level", "EPIC"));

        Assert.Multiple(() =>
        {
            Assert.That(stories.Select(issue => issue.Title), Is.EquivalentTo(new[] { "Passkeys", "Sign-in loops" }));
            Assert.That(epics.Select(issue => issue.Title), Is.EqualTo(new[] { "Authentication" }));
        });
    }

    [Test]
    public async Task Should_SelectOnlyTheUnscheduledStory_When_UnparentedIsAsked()
    {
        var parent = await Api.Issues(lead).CreateAsync(IssueBodies.New(project, epic, "Authentication"), Cancellation);
        await Api.Issues(lead).CreateAsync(IssueBodies.New(project, story, "Scheduled").With("parentKey", parent.Key), Cancellation);
        await Api.Issues(lead).CreateAsync(IssueBodies.New(project, story, "Unscheduled"), Cancellation);

        var listed = await Api.Issues(lead).ListAsync(project, Cancellation, ("level", "STORY"), ("unparented", "true"));

        Assert.That(listed.Select(issue => issue.Title), Is.EqualTo(new[] { "Unscheduled" }));
    }

    [Test]
    public async Task Should_RoundTripAgentEligibilityAndThePrUrl_When_Patched()
    {
        var created = await Api.Issues(lead).CreateAsync(IssueBodies.New(project, story, "Retry budget"), Cancellation);

        var patched = await Api.Issues(lead).UpdateAsync(
            created.Key,
            new CaseBody().With("agentEligible", true).With("prUrl", "https://github.com/northwind/acme/pull/482"),
            Cancellation);

        var read = await Api.Issues(lead).GetAsync(created.Key, Cancellation);
        var row = (await Api.Issues(lead).ListAsync(project, Cancellation)).Single(issue => issue.Key == created.Key);
        Assert.Multiple(() =>
        {
            Assert.That(created.AgentEligible, Is.False);
            Assert.That(created.PrUrl, Is.Null);
            Assert.That(patched.AgentEligible, Is.True);
            Assert.That(patched.PrUrl, Is.EqualTo("https://github.com/northwind/acme/pull/482"));
            Assert.That(read.AgentEligible, Is.True);
            Assert.That(row.AgentEligible, Is.True, "the list row is its own projection");
        });
    }

    [Test]
    public async Task Should_RecordAttachingAPrAsItsOwnAuditAction_When_APrUrlIsPatched()
    {
        var created = await Api.Issues(lead).CreateAsync(IssueBodies.New(project, story, "Retry budget"), Cancellation);

        await Api.Issues(lead).UpdateAsync(
            created.Key, new CaseBody().With("prUrl", "https://github.com/northwind/acme/pull/482"), Cancellation);

        var rows = await Access.AuditRowsAsync(company, "issue.pr_url_set", Cancellation);
        Assert.That(rows.Select(row => row.Changes["key"]), Is.EqualTo(new[] { created.Key }));
    }

    [Test]
    public async Task Should_ClearThePrUrl_When_ItIsSentBlank()
    {
        var created = await Api.Issues(lead).CreateAsync(IssueBodies.New(project, story, "Retry budget"), Cancellation);
        await Api.Issues(lead).UpdateAsync(created.Key, new CaseBody().With("prUrl", "https://example.test/pull/1"), Cancellation);

        var cleared = await Api.Issues(lead).UpdateAsync(created.Key, new CaseBody().With("prUrl", "  "), Cancellation);

        Assert.That(cleared.PrUrl, Is.Null);
    }

    [Test]
    public async Task Should_FilterOnAgentEligibilityInBothDirections_When_Asked()
    {
        var eligible = await Api.Issues(lead).CreateAsync(IssueBodies.New(project, story, "Retry budget"), Cancellation);
        await Api.Issues(lead).CreateAsync(IssueBodies.New(project, story, "Hand-written migration"), Cancellation);
        await Api.Issues(lead).UpdateAsync(eligible.Key, new CaseBody().With("agentEligible", true), Cancellation);

        var yes = await Api.Issues(lead).ListAsync(project, Cancellation, ("agentEligible", "true"));
        var no = await Api.Issues(lead).ListAsync(project, Cancellation, ("agentEligible", "false"));
        var all = await Api.Issues(lead).ListAsync(project, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(yes.Select(issue => issue.Title), Is.EqualTo(new[] { "Retry budget" }));
            Assert.That(no.Select(issue => issue.Title), Is.EqualTo(new[] { "Hand-written migration" }));
            Assert.That(all, Has.Count.EqualTo(2));
        });
    }

    [Test]
    public async Task Should_RefuseTheAssignee_When_TheyCannotOpenTheProject()
    {
        var response = await Api.Issues(lead).CreateRawAsync(
            IssueBodies.New(project, story, "Assigned to an outsider").With("assigneeId", noGrantId), null, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(response.Content, Does.Contain("not a member of this project"));
        });
    }

    [Test]
    public async Task Should_RankTheKeyMatchFirstAndStopAtTheCompany_When_Searching()
    {
        await Seed.StoryRowAsync(umbra, umbraProject, "ISSU-1", "Umbra's own story", Cancellation);
        var first = await Api.Issues(lead).CreateAsync(IssueBodies.New(project, story, "Sign in with a passkey"), Cancellation);
        await Api.Issues(lead).CreateAsync(IssueBodies.New(project, story, $"Mentions {first.Key} in its title"), Cancellation);

        var byKey = await Api.Issues(lead).SearchAsync(first.Key, null, Cancellation);
        var acrossTheBoundary = await Api.Issues(lead).SearchAsync("ISSU-", null, Cancellation);

        Assert.That(byKey, Is.Not.Empty);
        Assert.Multiple(() =>
        {
            Assert.That(byKey[0].Key, Is.EqualTo(first.Key), "the issue whose key matches, ahead of the one that merely names it");
            Assert.That(byKey[0].ProjectName, Is.EqualTo("Issue Project"));
            Assert.That(byKey[0].Status.Blocking, Is.False);
            Assert.That(acrossTheBoundary, Is.Empty);
        });
    }

    [Test]
    public async Task Should_CapAtTwentyOrTheClampedLimit_When_Searching()
    {
        await new IssueFlow(Api.Issues(lead), TrackerRows, company, project, Cancellation).FileAsync(story, "Findable subject", 22);

        var omitted = await Api.Issues(lead).SearchAsync("Findable subject", null, Cancellation);
        var five = await Api.Issues(lead).SearchAsync("Findable subject", 5, Cancellation);
        var fiveHundred = await Api.Issues(lead).SearchAsync("Findable subject", 500, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(omitted, Has.Count.EqualTo(20));
            Assert.That(five, Has.Count.EqualTo(5));
            Assert.That(fiveHundred, Has.Count.EqualTo(22), "clamped rather than refused");
        });
    }

    [TestCase("GET", "/api/v1/issues?projectId=00000000-0000-4000-8000-000000000001")]
    [TestCase("POST", "/api/v1/issues")]
    [TestCase("GET", "/api/v1/issues/ISSA-1")]
    [TestCase("PATCH", "/api/v1/issues/ISSA-1")]
    [TestCase("DELETE", "/api/v1/issues/ISSA-1")]
    [TestCase("GET", "/api/v1/issues/search?q=a")]
    public async Task Should_Answer401_When_TheCallerIsAnonymous(string method, string path)
    {
        var response = await Api.Operations(string.Empty).SendRawAsync(Enum.Parse<Method>(method, ignoreCase: true), path, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }
}

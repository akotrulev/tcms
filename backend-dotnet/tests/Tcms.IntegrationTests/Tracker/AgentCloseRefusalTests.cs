using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Tracker;

/// <summary>
/// Review to close: <c>reviewEnabledIssue</c> refuses the assignee, allows a second person and is off by default. Ports the Java
/// <c>tracker.AgentCloseRefusalTest</c> (plan 030 Q1).
/// </summary>
/// <remarks>
/// The guard binds the person as much as their assistant. The two board tests read boards that later tasks of plan 030 port, so on
/// .NET they stay red longer than the rest of the class.
/// </remarks>
[TestFixture]
[Category("BothBackends")]
public sealed class AgentCloseRefusalTests : BothBackendsTest
{
    private Guid company;
    private Guid project;
    private Guid danaId;
    private string admin = string.Empty;
    private string dana = string.Empty;

    [SetUp]
    public async Task SeedTheProject()
    {
        company = await Seed.TrackerCompanyAsync(Cancellation);
        project = await Seed.TrackerProjectAsync(company, "CLGA", "Atlas", Cancellation);
        var adminId = await Seed.TrackerMemberAsync(company, "L. Lead", RoleIds.TestLead, [project], Cancellation);
        danaId = await Seed.TrackerMemberAsync(company, "Dana Developer", RoleIds.TestEngineer, [project], Cancellation);
        admin = await IssuedSessionAsync(adminId, company);
        dana = await IssuedSessionAsync(danaId, company);
    }

    private IssueFlow DanasFlow => new(Api.Issues(dana), TrackerRows, company, project, Cancellation);

    private IssueFlow LeadsFlow => new(Api.Issues(admin), TrackerRows, company, project, Cancellation);

    private CloseGuardFlow Guard => new(Api, admin, project, LeadsFlow, DanasFlow, Cancellation);

    [Test]
    public async Task Should_RefuseTheAssigneeAndLeaveTheIssue_When_TheCloseGuardIsOn()
    {
        await Guard.SetAsync(true);
        var key = await Guard.ReadyToDeployAsync(Api.Issues(admin), "Task", "Rewrite the retry budget", danaId);

        var response = await Api.Issues(dana).TransitionRawAsync(key, await DanasFlow.StatusIdAsync("Done"), Cancellation);

        var read = await Api.Issues(dana).GetAsync(key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
            Assert.That(response.Content, Does.Contain("a second person"));
            Assert.That(read.Status.Name, Is.EqualTo("Ready to deploy"));
            Assert.That(read.DoneAt, Is.Null);
        });
    }

    [Test]
    public async Task Should_RecordTheRefusalOnTheIssuesHistory_When_TheAssigneeIsRefused()
    {
        await Guard.SetAsync(true);
        var key = await Guard.ReadyToDeployAsync(Api.Issues(admin), "Task", "Rewrite the retry budget", danaId);

        await Api.Issues(dana).TransitionRawAsync(key, await DanasFlow.StatusIdAsync("Done"), Cancellation);

        var rows = await Access.AuditRowsAsync(company, "issue.close_refused", Cancellation);
        Assert.That(rows.Select(row => (row.Changes["key"], row.Changes["to"])), Is.EqualTo(new[] { (key, "Done") }));
    }

    [Test]
    public async Task Should_RefuseAnAssistantAsItsOwnerIsRefused_When_TheCloseGuardIsOn()
    {
        await Guard.SetAsync(true);
        var key = await Guard.ReadyToDeployAsync(Api.Issues(admin), "Task", "Rewrite the retry budget", danaId);
        var assistant = await Api.Assistants(dana).ConnectAsync(
            new AssistantInput("claude-code", project), HttpStatusCode.Created, Cancellation);

        var response = await Api.Issues(assistant.Secret).TransitionRawAsync(key, await DanasFlow.StatusIdAsync("Done"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
        var rows = await Access.AuditRowsAsync(company, "issue.close_refused", Cancellation);
        Assert.That(rows, Has.Count.EqualTo(1));
    }

    [Test]
    public async Task Should_LetASecondPersonClose_When_TheCloseGuardIsOn()
    {
        await Guard.SetAsync(true);
        var key = await Guard.ReadyToDeployAsync(Api.Issues(admin), "Task", "Rewrite the retry budget", danaId);

        var closed = await Api.Issues(admin).TransitionAsync(key, await DanasFlow.StatusIdAsync("Done"), Cancellation);

        Assert.That(closed.DoneAt, Is.Not.Null);
    }

    [Test]
    public async Task Should_LetTheAssigneeClose_When_TheCloseGuardIsOff()
    {
        await Guard.SetAsync(false);
        var key = await Guard.ReadyToDeployAsync(Api.Issues(admin), "Task", "Rewrite the retry budget", danaId);

        var closed = await DanasFlow.MoveAsync(key, "Done");

        Assert.That(closed.DoneAt, Is.Not.Null);
    }

    [Test]
    public async Task Should_NotGuardTheIssue_When_NobodyIsAssigned()
    {
        await Guard.SetAsync(true);
        var key = await Guard.ReadyToDeployAsync(Api.Issues(admin), "Task", "Nobody has taken this", null);

        var closed = await DanasFlow.MoveAsync(key, "Done");

        Assert.That(closed.Status.Name, Is.EqualTo("Done"));
    }

    [Test]
    public async Task Should_GuardAnEpicAndWithholdDone_When_TheCloseGuardIsOn()
    {
        await Guard.SetAsync(true);
        var key = await Guard.ReadyToDeployAsync(Api.Issues(admin), "Epic", "Authentication", danaId);

        var response = await Api.Issues(dana).TransitionRawAsync(key, await DanasFlow.StatusIdAsync("Done"), Cancellation);

        var forDana = await DanasFlow.AllowedAsync(key);
        var forAdmin = await LeadsFlow.AllowedAsync(key);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
            Assert.That(response.Content, Does.Contain("a second person"));
            Assert.That(forDana, Does.Not.Contain("Done"), "so the drag never starts");
            Assert.That(forDana, Does.Contain("Rework"));
            Assert.That(forDana, Does.Contain("Blocked"));
            Assert.That(forAdmin, Does.Contain("Done"));
        });
    }

    [Test]
    public async Task Should_DropDoneFromTheIssueForTheAssigneeOnly_When_TheCloseGuardIsOn()
    {
        await Guard.SetAsync(true);
        var key = await Guard.ReadyToDeployAsync(Api.Issues(admin), "Task", "Rewrite the retry budget", danaId);

        var forDana = await DanasFlow.AllowedAsync(key);
        var forAdmin = await LeadsFlow.AllowedAsync(key);

        Assert.Multiple(() =>
        {
            Assert.That(forDana, Does.Not.Contain("Done"));
            Assert.That(forDana, Does.Contain("Rework"));
            Assert.That(forDana, Does.Contain("Blocked"));
            Assert.That(forAdmin, Does.Contain("Done"));
        });
    }

    [Test]
    public async Task Should_DropDoneFromTheBoardCardForTheAssigneeOnly_When_TheCloseGuardIsOn()
    {
        await Guard.SetAsync(true);
        var key = await Guard.ReadyToDeployAsync(Api.Issues(admin), "Task", "Rewrite the retry budget", danaId);

        var forDana = await Guard.BoardCardMovesAsync(dana, key);
        var forAdmin = await Guard.BoardCardMovesAsync(admin, key);

        Assert.Multiple(() =>
        {
            Assert.That(forDana, Does.Not.Contain("Done"));
            Assert.That(forDana, Does.Contain("Rework"));
            Assert.That(forAdmin, Does.Contain("Done"));
        });
    }

    [Test]
    public async Task Should_DropDoneFromThePersonalBoardCard_When_TheCloseGuardIsOn()
    {
        await Guard.SetAsync(true);
        var key = await Guard.ReadyToDeployAsync(Api.Issues(admin), "Task", "Rewrite the retry budget", danaId);

        var cards = await Api.Boards(dana).MineAsync(project, Cancellation);

        var card = cards.Single(candidate => candidate.Id == key);
        Assert.That(card.AllowedTransitions.Select(status => status.Name), Does.Not.Contain("Done"));
    }

    [Test]
    public async Task Should_BeOffUntilTurnedOnAndRoundTrip_When_TheSettingIsRead()
    {
        var before = await Api.Projects(admin).SettingsAsync(project, Cancellation);

        await Guard.SetAsync(true);
        var after = await Api.Projects(admin).SettingsAsync(project, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(before.ReviewEnabledIssue, Is.False);
            Assert.That(after.ReviewEnabledIssue, Is.True);
        });
    }
}

using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Tracker;

/// <summary>
/// <c>/projects/{projectId}/workflow</c>, the settings screen: seeded, replaced whole, and never left without a Done. Ports the Java
/// <c>tracker.WorkflowEndpointTest</c> (plan 030 Q1).
/// </summary>
/// <remarks>Each test has its own project, so nothing restores a workflow afterwards. One case is added: the anonymous <c>401</c>s.</remarks>
[TestFixture]
public sealed class WorkflowEndpointTests : ApiTest
{
    private static readonly string[] SeededStatuses =
    [
        "New", "Refining", "Ready to develop", "In progress", "In review", "Ready for test", "In test", "Ready to deploy", "Done",
        "Rework", "Blocked",
    ];

    private Guid company;
    private Guid project;
    private string lead = string.Empty;
    private string member = string.Empty;
    private Guid storyType;

    [SetUp]
    public async Task SeedTheProject()
    {
        company = await Seed.TrackerCompanyAsync(Cancellation);
        project = await Seed.TrackerProjectAsync(company, "FLWA", "Flow Project", Cancellation);
        var leadId = await Seed.TrackerMemberAsync(company, "Leonora Lead", RoleIds.Manager, [project], Cancellation);
        var memberId = await Seed.TrackerMemberAsync(company, "M. Member", RoleIds.Member, [project], Cancellation); // 034: was Viewer. A Member: reads the workflow, holds no project:settings to replace it.
        lead = await IssuedSessionAsync(leadId, company);
        member = await IssuedSessionAsync(memberId, company);
        storyType = await TrackerRows.TypeIdAsync(company, project, "Story", Cancellation);
    }

    private IssueFlow Flow => new(Api.Issues(lead), TrackerRows, company, project, Cancellation);

    [Test]
    public async Task Should_ServeAWorkflowNobodyConfigured_When_AProjectIsNew()
    {
        var workflow = await Api.Workflows(lead).GetAsync(project, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(workflow.Statuses.Select(status => status.Name), Is.EqualTo(SeededStatuses));
            Assert.That(workflow.Types.Select(type => type.Name), Is.EqualTo(new[] { "Epic", "Story", "Task", "Bug", "Spike", "Sub-task" }));
            Assert.That(workflow.Transitions, Is.Not.Empty);
        });
    }

    [Test]
    public async Task Should_LetOnlyReadyToDeployReachDone_When_TheWorkflowIsTheSeededOne()
    {
        var workflow = await Api.Workflows(lead).GetAsync(project, Cancellation);

        var names = workflow.Statuses.ToDictionary(status => status.Id, status => status.Name);
        var done = workflow.Statuses.Single(status => status.Name == "Done").Id;

        Assert.That(
            workflow.Transitions.Where(move => move.ToStatusId == done).Select(move => names[move.FromStatusId]),
            Is.EqualTo(new[] { "Ready to deploy" }));
    }

    [Test]
    public async Task Should_LetAMemberReadAndRefuseTheReplacement_When_TheyLackProjectSettings()
    {
        var served = await Api.Workflows(member).GetAsync(project, Cancellation);

        var response = await Api.Workflows(member).PutRawAsync(project, served, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(served.Statuses, Is.Not.Empty);
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
        });
    }

    [Test]
    public async Task Should_RenumberFromZeroWithNoDuplicate_When_TheStatusesAreReordered()
    {
        var served = await Api.Workflows(lead).GetAsync(project, Cancellation);

        var stored = await Api.Workflows(lead).PutAsync(project, served.WithFirstStatusLast(), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(
                stored.Statuses.Select(status => status.Name),
                Is.EqualTo(new[]
                {
                    "Refining", "Ready to develop", "In progress", "In review", "Ready for test", "In test", "Ready to deploy", "Done",
                    "Rework", "Blocked", "New",
                }));
            Assert.That(stored.Statuses.Select(status => status.Position), Is.EqualTo(new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 }));
        });
    }

    [Test]
    public async Task Should_KeepItsIdAndItsIssues_When_AStatusIsRenamed()
    {
        var served = await Api.Workflows(lead).GetAsync(project, Cancellation);
        var first = served.Statuses.Single(status => status.Name == "New").Id;
        var created = await Api.Issues(lead).CreateAsync(IssueBodies.New(project, storyType, "Something in the backlog"), Cancellation);

        await Api.Workflows(lead).PutAsync(project, served.WithStatusRenamed("New", "Icebox"), Cancellation);

        var read = await Api.Issues(lead).GetAsync(created.Key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(read.Status.Id, Is.EqualTo(first));
            Assert.That(read.Status.Name, Is.EqualTo("Icebox"));
        });
    }

    [Test]
    public async Task Should_Refuse_When_ThePutLeavesOutAStatusThatStillHoldsWork()
    {
        await Api.Issues(lead).CreateAsync(IssueBodies.New(project, storyType, "Something in the backlog"), Cancellation);
        var served = await Api.Workflows(lead).GetAsync(project, Cancellation);

        var response = await Api.Workflows(lead).PutRawAsync(project, served.WithoutStatus("New"), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
            Assert.That(response.Content, Does.Contain("in New"));
        });
    }

    [Test]
    public async Task Should_DropTheStatus_When_ThePutRemovesAnEmptyOne()
    {
        var served = await Api.Workflows(lead).GetAsync(project, Cancellation);

        var stored = await Api.Workflows(lead).PutAsync(project, served.WithoutStatus("Blocked"), Cancellation);

        Assert.That(stored.Statuses.Select(status => status.Name), Does.Not.Contain("Blocked"));
    }

    [Test]
    public async Task Should_Refuse_When_ThePutWouldLeaveNoDoneStatus()
    {
        var served = await Api.Workflows(lead).GetAsync(project, Cancellation);

        var response = await Api.Workflows(lead).PutRawAsync(project, served.WithoutStatus("Done"), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
            Assert.That(response.Content, Does.Contain("Keep one status that means done"));
        });
    }

    [Test]
    public async Task Should_MoveItsIssuesInTheSameTransaction_When_AStatusIsRemoved()
    {
        var created = await Api.Issues(lead).CreateAsync(IssueBodies.New(project, storyType, "Something in the backlog"), Cancellation);
        var first = await Flow.StatusIdAsync("New");
        var ready = await Flow.StatusIdAsync("Ready to develop");

        var removed = await Api.Workflows(lead).RemoveStatusRawAsync(project, first, ready, Cancellation);

        Assert.That(removed.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), removed.Content);
        var read = await Api.Issues(lead).GetAsync(created.Key, Cancellation);
        var after = await Api.Workflows(lead).GetAsync(project, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(read.Status.Name, Is.EqualTo("Ready to develop"));
            Assert.That(after.Statuses.Select(status => status.Name), Does.Not.Contain("New"));
        });
    }

    [Test]
    public async Task Should_Answer422NamingBothAndStoreNothing_When_TwoStatusesAreBlocking()
    {
        var served = await Api.Workflows(lead).GetAsync(project, Cancellation);

        var response = await Api.Workflows(lead).PutRawAsync(project, served.WithBlocking("Rework", true), Cancellation);

        var after = await Api.Workflows(lead).GetAsync(project, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.UnprocessableEntity), response.Content);
            Assert.That(response.Content, Does.Contain("Rework"));
            Assert.That(response.Content, Does.Contain("Blocked"));
            Assert.That(after.Statuses.Where(status => status.Blocking).Select(status => status.Name), Is.EqualTo(new[] { "Blocked" }));
        });
    }

    [Test]
    public async Task Should_MoveTheBlockingFlag_When_TheDocumentSaysSo()
    {
        var served = await Api.Workflows(lead).GetAsync(project, Cancellation);

        var stored = await Api.Workflows(lead).PutAsync(
            project, served.WithBlocking("Blocked", false).WithBlocking("Rework", true), Cancellation);

        Assert.That(stored.Statuses.Where(status => status.Blocking).Select(status => status.Name), Is.EqualTo(new[] { "Rework" }));
    }

    [Test]
    public async Task Should_RewriteTheRememberedOrigin_When_TheRememberedStatusIsRemoved()
    {
        var created = await Api.Issues(lead).CreateAsync(IssueBodies.New(project, storyType, "Waiting on the vendor"), Cancellation);
        await Flow.MoveThroughAsync(created.Key, "Refining", "Ready to develop", "In progress", "Blocked");
        var before = await Api.Issues(lead).GetAsync(created.Key, Cancellation);

        var removed = await Api.Workflows(lead).RemoveStatusRawAsync(
            project, await Flow.StatusIdAsync("In progress"), await Flow.StatusIdAsync("Ready to develop"), Cancellation);

        Assert.That(removed.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), removed.Content);
        var blocked = await Api.Issues(lead).GetAsync(created.Key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(before.BlockedFromStatus?.Name, Is.EqualTo("In progress"));
            Assert.That(blocked.Status.Name, Is.EqualTo("Blocked"));
            Assert.That(blocked.BlockedFromStatus?.Name, Is.EqualTo("Ready to develop"));
            Assert.That(blocked.AllowedTransitions.Select(status => status.Name), Does.Contain("Ready to develop"));
        });
    }

    [Test]
    public async Task Should_Refuse_When_TheLastDoneStatusIsRemoved()
    {
        var response = await Api.Workflows(lead).RemoveStatusRawAsync(
            project, await Flow.StatusIdAsync("Done"), await Flow.StatusIdAsync("Ready to develop"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
    }

    [Test]
    public async Task Should_Answer404_When_TheCallerCannotSeeTheProject()
    {
        var response = await Api.Workflows(lead).GetRawAsync(Ids.NewId(), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
    }

    [TestCase("GET", "/api/v1/projects/00000000-0000-4000-8000-000000000001/workflow")]
    [TestCase("PUT", "/api/v1/projects/00000000-0000-4000-8000-000000000001/workflow")]
    [TestCase("DELETE", "/api/v1/projects/00000000-0000-4000-8000-000000000001/workflow/statuses/00000000-0000-4000-8000-000000000002")]
    public async Task Should_Answer401_When_TheCallerIsAnonymous(string method, string path)
    {
        var response = await Api.Operations(string.Empty).SendRawAsync(Enum.Parse<Method>(method, ignoreCase: true), path, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }
}

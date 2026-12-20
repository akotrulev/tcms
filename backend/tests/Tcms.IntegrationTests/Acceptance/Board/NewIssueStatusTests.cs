using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Board;

/// <summary>
/// AC3 of <c>docs/specs/2026-12-20-three-column-board-design.md</c>: where new work starts (TP-025–TP-030). The start status is the
/// first one by position for a type that needs refinement and the <c>TO_DO</c>-role one otherwise; a <c>statusId</c> is honoured unless it
/// is of kind <c>DONE</c>. Red until B3: the old rule takes the first status for every type, and <c>statusId</c> answers <c>501</c> until then.
/// </summary>
[TestFixture]
public sealed class NewIssueStatusTests : BoardTest
{
    private const string Unknown = "11111111-1111-4111-8111-111111111111";

    [TestCase("Epic")]
    [TestCase("Story")]
    [Category("AC3"), Category("TP-025"), Category("TC-BRD-022")]
    public async Task Should_StartInTheFirstStatus_When_TheTypeNeedsRefinement(string typeName)
    {
        var first = await BoardRows.FirstStatusIdAsync(World.Company, World.Yard.Id, Cancellation);
        var key = await Stage.CreateAsync(World.Yard, typeName, $"A rough {typeName}");

        var created = await MemberIssues.GetAsync(key, Cancellation);

        Assert.That(created.Status.Id, Is.EqualTo(first), $"{typeName} {key}");
    }

    [TestCase("Task")]
    [TestCase("Bug")]
    [TestCase("Spike")]
    [TestCase("Sub-task")]
    [Category("AC3"), Category("TP-026"), Category("TC-BRD-022")]
    public async Task Should_StartInTheToDoStatus_When_TheTypeDoesNotNeedRefinement(string typeName)
    {
        var toDo = await Stage.StatusAsync(World.Yard, IssueStatusRole.TO_DO);
        var key = await Stage.CreateAsync(World.Yard, typeName, $"A ready {typeName}");

        var created = await MemberIssues.GetAsync(key, Cancellation);

        Assert.That(created.Status.Id, Is.EqualTo(toDo), $"{typeName} {key}");
    }

    [Test, Category("AC3"), Category("TP-027"), Category("TC-BRD-022")]
    public async Task Should_FindTheStartStatusByRoleAndPosition_When_TheManagerHasRenamedThem()
    {
        var toDo = await Stage.StatusAsync(World.Yard, IssueStatusRole.TO_DO);
        var first = await BoardRows.FirstStatusIdAsync(World.Company, World.Yard.Id, Cancellation);
        var workflow = await Stage.WorkflowAsync(World.Yard);
        await Stage.SaveWorkflowAsync(World.Yard, workflow.WithStatusNamed(toDo, "Queue").WithStatusNamed(first, "Fresh"));

        var task = await Stage.CreateAsync(World.Yard, "Task", "After the rename");
        var story = await Stage.CreateAsync(World.Yard, "Story", "After the rename");

        var created = (await MemberIssues.GetAsync(task, Cancellation), await MemberIssues.GetAsync(story, Cancellation));
        Assert.That((created.Item1.Status.Id, created.Item2.Status.Id), Is.EqualTo((toDo, first)));
    }

    [TestCase("Task", IssueStatusRole.WORKING)]
    [TestCase("Story", IssueStatusRole.TO_DO)]
    [Category("AC3"), Category("TP-028"), Category("TC-BRD-023")]
    public async Task Should_StartInTheStatusGiven_When_StatusIdIsNotOfKindDone(string typeName, IssueStatusRole role)
    {
        var status = await Stage.StatusAsync(World.Yard, role);
        var typeId = await MemberIssues.TypeIdAsync(World.Yard.Id, typeName, Cancellation);
        var body = IssueBodies.New(World.Yard.Id, typeId, "Created in a column").With("statusId", status);

        var created = await MemberIssues.CreateAsync(body, Cancellation);

        Assert.That(created.Status.Id, Is.EqualTo(status), $"{typeName} created with statusId {role}");
    }

    [TestCase(false)]
    [TestCase(true)]
    [Category("AC3"), Category("TP-029"), Category("TC-BRD-023")]
    public async Task Should_Refuse422AndCreateNothing_When_StatusIdIsOfKindDone(bool wontDo)
    {
        var doneRole = await Stage.StatusAsync(World.Yard, IssueStatusRole.DONE);
        var status = wontDo ? await Stage.AddWontDoAsync(World.Yard) : doneRole;
        var issuesBefore = await TrackerRows.IssueCountAsync(World.Company, World.Yard.Id, Cancellation);
        var counterBefore = await BoardRows.NextIssueNumberAsync(World.Company, World.Yard.Id, Cancellation);
        var typeId = await MemberIssues.TypeIdAsync(World.Yard.Id, "Task", Cancellation);

        var response = await MemberIssues.CreateRawAsync(
            IssueBodies.New(World.Yard.Id, typeId, "Created as done").With("statusId", status), null, Cancellation);

        var issuesAfter = await TrackerRows.IssueCountAsync(World.Company, World.Yard.Id, Cancellation);
        var counterAfter = await BoardRows.NextIssueNumberAsync(World.Company, World.Yard.Id, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.UnprocessableEntity), response.Content);
            Assert.That(ApiClient.Deserialize<Problem>(response).Type, Is.EqualTo("status-not-allowed"));
            Assert.That(issuesAfter, Is.EqualTo(issuesBefore), "issues");
            Assert.That(counterAfter, Is.EqualTo(counterBefore), "key counter");
        });
    }

    [TestCase("another project")]
    [TestCase("another company")]
    [TestCase("unknown")]
    [Category("AC3"), Category("TP-030"), Category("TC-BRD-023")]
    public async Task Should_Refuse400NamingStatusIdAndCreateNothing_When_StatusIdIsNotOfTheProject(string source)
    {
        var other = await Stage.ProjectAsync("OTH", ProjectShape.Solo);
        var foreign = source switch
        {
            "another project" => await Stage.StatusAsync(other, IssueStatusRole.WORKING),
            "another company" => await BoardRows.FirstStatusIdAsync(World.UmbraCompany, World.UmbraProject, Cancellation),
            _ => Guid.Parse(Unknown),
        };
        var issuesBefore = await TrackerRows.IssueCountAsync(World.Company, World.Yard.Id, Cancellation);
        var typeId = await MemberIssues.TypeIdAsync(World.Yard.Id, "Task", Cancellation);

        var response = await MemberIssues.CreateRawAsync(
            IssueBodies.New(World.Yard.Id, typeId, "Created in a foreign status").With("statusId", foreign), null, Cancellation);

        var issuesAfter = await TrackerRows.IssueCountAsync(World.Company, World.Yard.Id, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.FieldErrors(response, "statusId"), Is.Not.Empty);
            Assert.That(issuesAfter, Is.EqualTo(issuesBefore));
        });
    }
}

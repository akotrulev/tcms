using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Stacks;

/// <summary>
/// AC2 and the reorder rules (TP-037–TP-039): only a Manager manages stacks; a Member, an assistant of either, and a CI credential are
/// refused on each of the six operations, cell by cell, and a refusal changes nothing and leaves no audit row. Everyone who can read
/// the project, a CI credential included, reads the list. The reorder refusals follow the contract (<c>422 stack-order-incomplete</c> for a
/// missing, repeated, archived, unknown or foreign id), which supersedes the test plan's 404 for an unknown id.
/// </summary>
[TestFixture]
public sealed class StackAccessTests : StacksTest
{
    private const string Unknown = "11111111-1111-4111-8111-111111111111";

    private static readonly TestCaseData[] Refusals =
    [
        .. from actor in new[] { "Member", "MemberAssistant", "ManagerAssistant", "Ci" }
           from action in StackActions.Names
           select new TestCaseData(actor, action).SetArgDisplayNames(actor, action),
    ];

    [TestCaseSource(nameof(Refusals))]
    [Category("AC2"), Category("TP-038")]
    public async Task Should_Answer403AndChangeNothing_When_TheActorIsNotAManager(string actor, string action)
    {
        var backend = await Flow.StackAsync("Backend", "2.4.0");
        var frontend = await Flow.StackAsync("Frontend", "1.1.0");
        var legacy = await Flow.ArchivedStackAsync("Legacy");
        var targets = new StackActions.Targets(World.Project, backend.Stack, legacy, [frontend.Stack, backend.Stack, World.Main]);
        var countsBefore = await StackRows.OpenReleaseCountsAsync(World.Company, World.Project, Cancellation);
        var auditBefore = await AuditRowsAboutAsync(backend.Stack, legacy);

        var response = await StackActions.AskAsync(Api.Stacks(Actor(actor).Token), action, targets, Cancellation);

        var countsAfter = await StackRows.OpenReleaseCountsAsync(World.Company, World.Project, Cancellation);
        var order = await StackRows.StackNamesByPositionAsync(World.Company, World.Project, Cancellation);
        var auditAfter = await AuditRowsAboutAsync(backend.Stack, legacy);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
            Assert.That(countsAfter, Is.EqualTo(countsBefore), "nothing was added, archived, unarchived or deleted");
            Assert.That(order, Is.EqualTo(new[] { "Main", "Backend", "Frontend" }), "nothing was renamed or moved");
            Assert.That(auditAfter, Is.EqualTo(auditBefore), "a refusal leaves no audit row");
        });
    }

    [Test, Category("AC2"), Category("TP-038")]
    public async Task Should_DoEachOfTheSixOperations_When_TheCallerIsAManager()
    {
        var added = await ManagerStacks.CreateRawAsync(World.Project, new CaseBody().With("name", "Backend"), null, Cancellation);
        var stack = ApiClient.Deserialize<Stack>(added);
        var renamed = await ManagerStacks.UpdateRawAsync(stack.Id, new CaseBody().With("name", "Server"), Cancellation);
        var reordered = await ManagerStacks.ReorderRawAsync(World.Project, [stack.Id, World.Main], Cancellation);
        var archived = await ManagerStacks.ArchiveRawAsync(stack.Id, Cancellation);
        var unarchived = await ManagerStacks.UnarchiveRawAsync(stack.Id, Cancellation);
        var deleted = await ManagerStacks.DeleteRawAsync(stack.Id, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(added.StatusCode, Is.EqualTo(HttpStatusCode.Created), added.Content);
            Assert.That(renamed.StatusCode, Is.EqualTo(HttpStatusCode.OK), renamed.Content);
            Assert.That(reordered.StatusCode, Is.EqualTo(HttpStatusCode.OK), reordered.Content);
            Assert.That(archived.StatusCode, Is.EqualTo(HttpStatusCode.OK), archived.Content);
            Assert.That(unarchived.StatusCode, Is.EqualTo(HttpStatusCode.OK), unarchived.Content);
            Assert.That(deleted.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), deleted.Content);
        });
    }

    [TestCase("Manager")]
    [TestCase("Member")]
    [TestCase("ManagerAssistant")]
    [TestCase("MemberAssistant")]
    [TestCase("Ci")]
    [Category("AC2"), Category("TP-039")]
    public async Task Should_ListTheStacks_When_TheCallerCanReadTheProject(string actor)
    {
        var listed = await Api.Stacks(Actor(actor).Token).ListAsync(World.Project, false, Cancellation);

        Assert.That(listed.Select(stack => stack.Name), Is.EqualTo(new[] { "Main" }));
    }

    [TestCase(Method.Get, "/api/v1/projects/" + Unknown + "/stacks")]
    [TestCase(Method.Post, "/api/v1/projects/" + Unknown + "/stacks")]
    [TestCase(Method.Put, "/api/v1/projects/" + Unknown + "/stacks/order")]
    [TestCase(Method.Patch, "/api/v1/stacks/" + Unknown)]
    [TestCase(Method.Delete, "/api/v1/stacks/" + Unknown)]
    [TestCase(Method.Post, "/api/v1/stacks/" + Unknown + "/archive")]
    [TestCase(Method.Post, "/api/v1/stacks/" + Unknown + "/unarchive")]
    [Category("AC2"), Category("TP-039")]
    public async Task Should_Answer401_When_TheCallerIsAnonymous(Method method, string path)
    {
        var response = await Api.Operations(string.Empty).SendRawAsync(method, path, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test, Category("AC5"), Category("TP-037")]
    public async Task Should_RewritePositionsFromZero_When_EveryActiveStackIsNamedOnce()
    {
        var backend = await Flow.StackAsync("Backend");
        var frontend = await Flow.StackAsync("Frontend");

        var response = await ManagerStacks.ReorderRawAsync(World.Project, [frontend.Stack, World.Main, backend.Stack], Cancellation);

        var served = ApiClient.Deserialize<List<Stack>>(response);
        var order = await StackRows.StackNamesByPositionAsync(World.Company, World.Project, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            Assert.That(served.Select(stack => stack.Name), Is.EqualTo(new[] { "Frontend", "Main", "Backend" }));
            Assert.That(served.Select(stack => stack.Position), Is.EqualTo(new[] { 0, 1, 2 }));
            Assert.That(order, Is.EqualTo(new[] { "Frontend", "Main", "Backend" }));
        });
    }

    [TestCase("missing")]
    [TestCase("repeated")]
    [TestCase("archived")]
    [TestCase("unknown")]
    [TestCase("foreign")]
    [Category("AC5"), Category("AC24"), Category("TP-037")]
    public async Task Should_Answer422AndMoveNothing_When_TheOrderIsNotEveryActiveStackOnce(string flaw)
    {
        var backend = await Flow.StackAsync("Backend");
        var legacy = await Flow.ArchivedStackAsync("Legacy");
        var order = StackOrders.Flawed(flaw, World.Main, backend.Stack, legacy, World.UmbraMain);

        var response = await ManagerStacks.ReorderRawAsync(World.Project, order, Cancellation);

        var after = await StackRows.StackNamesByPositionAsync(World.Company, World.Project, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.UnprocessableEntity), response.Content);
            Assert.That(ApiClient.Deserialize<Problem>(response).Type, Is.EqualTo("stack-order-incomplete"));
            Assert.That(after, Is.EqualTo(new[] { "Main", "Backend" }), "nothing moved");
        });
    }

    private async Task<long> AuditRowsAboutAsync(params Guid[] targets)
    {
        long rows = 0;
        foreach (var target in targets)
        {
            rows += await StackRows.AuditEventsAboutAsync(World.Company, target, Cancellation);
        }

        return rows;
    }
}

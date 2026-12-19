using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Integration;

/// <summary>
/// <c>/projects/{projectId}/tracker/bindings</c> and <c>…/connected-members</c>, both backends (plan 029 D1). The Java is
/// <c>TrackerBindingController</c>: list <c>:48</c>, get <c>:56</c>, connectedMembers <c>:72</c>, create <c>:80</c>, update
/// <c>:103</c>, delete <c>:115</c>. No route here calls a tracker.
/// </summary>
[TestFixture]
[Category("BothBackends")]
public sealed class TrackerBindingRouteTests : BothBackendsTest
{
    private const string SeeDetail = "You do not have permission to see this project's tracker settings.";
    private const string ChangeDetail = "You do not have permission to change this project's tracker settings.";
    private const string Hint = "…ZzZz";

    private IntegrationWorld world = null!;
    private Guid binding;
    private string lead = string.Empty;
    private string engineer = string.Empty;
    private string outsider = string.Empty;

    public delegate Task<RestResponse> BindingCall(
        TrackerBindingClient bindings, Guid project, Guid binding, CancellationToken cancellationToken);

    private static IEnumerable<TestCaseData> Reads()
    {
        yield return Call("list", (bindings, project, _, ct) => bindings.ListRawAsync(project, ct));
        yield return Call("get", (bindings, project, id, ct) => bindings.GetRawAsync(project, id, ct));
        yield return Call("connected-members", (bindings, project, _, ct) => bindings.ConnectedMembersRawAsync(project, ct));
    }

    private static IEnumerable<TestCaseData> Writes()
    {
        yield return Call("create", (bindings, project, _, ct) => bindings.CreateRawAsync(project, IntegrationBodies.Binding("MINE"), ct));
        yield return Call(
            "update", (bindings, project, id, ct) => bindings.PatchRawAsync(project, id, new CaseBody().With("externalProject", "THEIRS"), null, ct));
        yield return Call("delete", (bindings, project, id, ct) => bindings.DeleteRawAsync(project, id, ct));
    }

    private static IEnumerable<TestCaseData> Operations() => Reads().Concat(Writes());

    private static IEnumerable<TestCaseData> RowOperations() =>
        Operations().Where(row => (string)row.Arguments[1]! is "get" or "update" or "delete");

    private static TestCaseData Call(string name, BindingCall call) => new TestCaseData(call, name).SetArgDisplayNames(name);

    [SetUp]
    public async Task SeedABoundProject()
    {
        world = await new IntegrationSeeder(Seed).SeedAsync(Cancellation);
        binding = await Seed.TrackerBindingAsync(
            world.Acme, world.Banking, new TrackerBindingRow("JIRA_CLOUD", IntegrationBodies.PublicHost, "PAY", true), Cancellation);
        lead = await IssuedSessionAsync(world.Lead, world.Acme);
        engineer = await IssuedSessionAsync(world.Engineer, world.Acme);
        outsider = await IssuedSessionAsync(world.Outsider, world.Umbra);
    }

    [TestCase(Method.Get, "bindings")]
    [TestCase(Method.Post, "bindings")]
    [TestCase(Method.Get, "bindings/00000000-0000-4000-8000-000000000001")]
    [TestCase(Method.Patch, "bindings/00000000-0000-4000-8000-000000000001")]
    [TestCase(Method.Delete, "bindings/00000000-0000-4000-8000-000000000001")]
    [TestCase(Method.Get, "connected-members")]
    public async Task Should_Answer401_When_TheCallerIsAnonymous(Method method, string suffix)
    {
        var response = await Api.Operations(string.Empty).SendRawAsync(
            method, $"/api/v1/projects/{world.Banking:D}/tracker/{suffix}", Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Should_ListTheDefaultFirst_When_TheLeadReads()
    {
        var other = await Seed.TrackerBindingAsync(
            world.Acme, world.Banking, new TrackerBindingRow("AZURE_DEVOPS", IntegrationBodies.PublicHost, "acme/payments", false), Cancellation);

        var response = await Api.TrackerBindings(lead).ListRawAsync(world.Banking, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        Assert.That(ApiClient.Deserialize<List<TrackerBinding>>(response).Select(row => row.Id), Is.EqualTo(new[] { binding, other }));
    }

    [Test]
    public async Task Should_ServeTheBinding_When_TheLeadReadsIt()
    {
        var response = await Api.TrackerBindings(lead).GetRawAsync(world.Banking, binding, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var read = ApiClient.Deserialize<TrackerBinding>(response);
        Assert.Multiple(() =>
        {
            Assert.That(read.Id, Is.EqualTo(binding));
            Assert.That(read.ProjectId, Is.EqualTo(world.Banking));
            Assert.That(read.Provider, Is.EqualTo(TrackerProvider.JIRA_CLOUD));
            Assert.That(read.BaseUrl, Is.EqualTo(IntegrationBodies.PublicHost));
            Assert.That(read.ExternalProject, Is.EqualTo("PAY"));
            Assert.That(read.IsDefault, Is.True);
            Assert.That(read.Enabled, Is.True);
            Assert.That(read.LockVersion, Is.Zero);
        });
    }

    [Test]
    public async Task Should_ServeANameAndAStatePerBoundHost_When_TheLeadReadsConnectedMembers()
    {
        await Seed.TrackerIdentityAsync(world.Acme, world.Engineer, IntegrationBodies.PublicHost, Hint, Cancellation);

        var response = await Api.TrackerBindings(lead).ConnectedMembersRawAsync(world.Banking, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var rows = ApiClient.Deserialize<List<TrackerConnectedMember>>(response);
        var served = new ServedJson(ApiClient.Body(response));
        Assert.Multiple(() =>
        {
            Assert.That(rows.Select(row => row.User.Id), Is.EquivalentTo(new[] { world.Lead, world.Engineer, world.Viewer }));
            Assert.That(rows.Single(row => row.User.Id == world.Engineer).Hosts.Select(host => host.State), Is.EqualTo(new[] { TrackerConnectionState.CONNECTED }));
            Assert.That(rows.Single(row => row.User.Id == world.Lead).Hosts.Select(host => host.State), Is.EqualTo(new[] { TrackerConnectionState.NOT_CONNECTED }));
            Assert.That(served.ItemNames(), Is.EquivalentTo(new[] { "user", "hosts" }));
            Assert.That(served.NestedItemNames("hosts"), Is.EquivalentTo(new[] { "provider", "baseUrl", "state" }));
            Assert.That(ApiClient.Body(response).Contains(Hint, StringComparison.Ordinal), Is.False, "a colleague's secret hint is served");
        });
    }

    [TestCaseSource(nameof(Reads))]
    public async Task Should_Answer403OnSeeing_When_ATestEngineerReads(BindingCall call, string operation)
    {
        var response = await call(Api.TrackerBindings(engineer), world.Banking, binding, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), $"{operation}: {response.Content}");
        var problem = ApiClient.Deserialize<Problem>(response);
        Assert.Multiple(() =>
        {
            Assert.That(problem.Detail, Is.EqualTo(SeeDetail));
            Assert.That(problem.Permission, Is.EqualTo("integration:manage"));
            Assert.That(problem.Scope, Is.EqualTo(ProblemScope.PROJECT));
        });
    }

    [TestCaseSource(nameof(Writes))]
    public async Task Should_Answer403OnChanging_When_ATestEngineerWrites(BindingCall call, string operation)
    {
        var response = await call(Api.TrackerBindings(engineer), world.Banking, binding, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), $"{operation}: {response.Content}");
        var still = await Api.TrackerBindings(lead).ListRawAsync(world.Banking, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.Deserialize<Problem>(response).Detail, Is.EqualTo(ChangeDetail));
            Assert.That(ApiClient.Deserialize<List<TrackerBinding>>(still).Select(row => row.ExternalProject), Is.EqualTo(new[] { "PAY" }));
        });
    }

    [TestCaseSource(nameof(Operations))]
    public async Task Should_Answer404WithNoBody_When_TheProjectIsAnotherClients(BindingCall call, string operation)
    {
        var response = await call(Api.TrackerBindings(outsider), world.Banking, binding, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), $"{operation}: {response.Content}");
        Assert.That(ApiClient.Body(response), Is.Empty, "no existence oracle");
    }

    [TestCaseSource(nameof(RowOperations))]
    public async Task Should_Answer404_When_TheBindingIsASiblingProjects(BindingCall call, string operation)
    {
        var response = await call(Api.TrackerBindings(lead), world.Payments, binding, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), $"{operation}: {response.Content}");
    }

    [TestCase("http://192.0.2.10", "MINE", "baseUrl")]
    [TestCase(IntegrationBodies.PublicHost, " ", "externalProject")]
    public async Task Should_Answer400OnTheField_When_TheBindingIsInvalid(string baseUrl, string externalProject, string field)
    {
        var response = await Api.TrackerBindings(lead).CreateRawAsync(
            world.Banking, IntegrationBodies.Binding(externalProject, baseUrl), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.ErrorFields(response), Is.EqualTo(new[] { field }));
    }

    [Test]
    public async Task Should_Answer201AsTheDefault_When_TheProjectsFirstBindingDidNotAsk()
    {
        var response = await Api.TrackerBindings(lead).CreateRawAsync(world.Payments, IntegrationBodies.Binding("PAY"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
        var created = ApiClient.Deserialize<TrackerBinding>(response);
        var read = await Api.TrackerBindings(lead).GetRawAsync(world.Payments, created.Id, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(
                ApiClient.Header(response, "Location"),
                Is.EqualTo($"/api/v1/projects/{world.Payments:D}/tracker/bindings/{created.Id:D}"));
            Assert.That(created.ExternalProject, Is.EqualTo("PAY"));
            Assert.That(created.IsDefault, Is.True);
            Assert.That(ApiClient.Deserialize<TrackerBinding>(read).ProjectId, Is.EqualTo(world.Payments));
        });
    }

    [Test]
    public async Task Should_Answer409AlreadyBound_When_TheSameTrackerProjectIsBoundTwice()
    {
        var response = await Api.TrackerBindings(lead).CreateRawAsync(world.Banking, IntegrationBodies.Binding("PAY"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
        Assert.That(ApiClient.Deserialize<Problem>(response).Title, Is.EqualTo("Already bound"));
    }

    [Test]
    public async Task Should_ApplyThePatch_When_IfMatchIsTheStoredVersion()
    {
        var response = await Api.TrackerBindings(lead).PatchRawAsync(
            world.Banking, binding, new CaseBody().With("externalProject", "ONCE"), "0", Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var updated = ApiClient.Deserialize<TrackerBinding>(response);
        Assert.Multiple(() =>
        {
            Assert.That(updated.ExternalProject, Is.EqualTo("ONCE"));
            Assert.That(updated.LockVersion, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task Should_Answer409_When_IfMatchHasMovedOn()
    {
        var response = await Api.TrackerBindings(lead).PatchRawAsync(
            world.Banking, binding, new CaseBody().With("externalProject", "TWICE"), "7", Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
        Assert.That(ApiClient.Deserialize<Problem>(response).Title, Is.EqualTo("Someone else saved first"));
    }

    [Test]
    public async Task Should_Answer400OnIsDefault_When_TheCurrentDefaultIsCleared()
    {
        var response = await Api.TrackerBindings(lead).PatchRawAsync(
            world.Banking, binding, new CaseBody().With("isDefault", false), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.ErrorFields(response), Is.EqualTo(new[] { "isDefault" }));
    }

    [Test]
    public async Task Should_Answer204AndPromoteTheOldest_When_TheDefaultIsDeleted()
    {
        var other = await Seed.TrackerBindingAsync(
            world.Acme, world.Banking, new TrackerBindingRow("AZURE_DEVOPS", IntegrationBodies.PublicHost, "acme/payments", false), Cancellation);

        var response = await Api.TrackerBindings(lead).DeleteRawAsync(world.Banking, binding, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), response.Content);
        var left = ApiClient.Deserialize<List<TrackerBinding>>(await Api.TrackerBindings(lead).ListRawAsync(world.Banking, Cancellation));
        Assert.Multiple(() =>
        {
            Assert.That(left.Select(row => row.Id), Is.EqualTo(new[] { other }));
            Assert.That(left.Select(row => row.IsDefault), Is.EqualTo(new[] { true }));
        });
    }
}

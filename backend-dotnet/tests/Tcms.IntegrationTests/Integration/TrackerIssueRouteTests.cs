using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Integration;

/// <summary>
/// <c>/projects/{projectId}/tracker/issues</c>, both backends (plan 029 D1). The Java is <c>TrackerIssueController</c>: search
/// <c>:53</c>, lookup <c>:70</c>, file <c>:81</c>. Banking is bound and no caller has a connection, so no request here reaches a
/// tracker: the answers are the ones given before the call would be made, and a replay from the ledger.
/// </summary>
[TestFixture]
[Category("BothBackends")]
public sealed class TrackerIssueRouteTests : BothBackendsTest
{
    private IntegrationWorld world = null!;
    private Guid binding;
    private string lead = string.Empty;
    private string engineer = string.Empty;
    private string viewer = string.Empty;
    private string outsider = string.Empty;

    public delegate Task<RestResponse> IssueCall(TrackerIssueClient issues, Guid project, CancellationToken cancellationToken);

    private static IEnumerable<TestCaseData> Operations()
    {
        yield return Call("search", (issues, project, ct) => issues.SearchRawAsync(project, "rounding", null, ct));
        yield return Call("lookup", (issues, project, ct) => issues.LookupRawAsync(project, "10042", null, ct));
        yield return Call("file", (issues, project, ct) => issues.FileRawAsync(project, IntegrationBodies.Issue("Rounding"), null, ct));
    }

    private static TestCaseData Call(string name, IssueCall call) => new TestCaseData(call, name).SetArgDisplayNames(name);

    [SetUp]
    public async Task SeedABoundProject()
    {
        world = await new IntegrationSeeder(Seed).SeedAsync(Cancellation);
        binding = await Seed.TrackerBindingAsync(
            world.Acme, world.Banking, new TrackerBindingRow("JIRA_CLOUD", IntegrationBodies.PublicHost, "PAY", true), Cancellation);
        lead = await IssuedSessionAsync(world.Lead, world.Acme);
        engineer = await IssuedSessionAsync(world.Engineer, world.Acme);
        viewer = await IssuedSessionAsync(world.Viewer, world.Acme);
        outsider = await IssuedSessionAsync(world.Outsider, world.Umbra);
    }

    [TestCase(Method.Get, "?q=rounding")]
    [TestCase(Method.Get, "/10042")]
    [TestCase(Method.Post, "")]
    public async Task Should_Answer401_When_TheCallerIsAnonymous(Method method, string suffix)
    {
        var response = await Api.Operations(string.Empty).SendRawAsync(
            method, $"/api/v1/projects/{world.Banking:D}/tracker/issues{suffix}", Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Should_SearchAsNotConnected_When_TheCallerHasNoConnection()
    {
        var response = await Api.TrackerIssues(engineer).SearchRawAsync(world.Banking, "rounding", null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var answer = ApiClient.Deserialize<TrackerIssueSearch>(response);
        Assert.Multiple(() =>
        {
            Assert.That(answer.State, Is.EqualTo(TrackerIssueAvailability.NOT_CONNECTED), "a 401 would trip session recovery");
            Assert.That(answer.Issues, Is.Empty);
        });
    }

    [Test]
    public async Task Should_LookUpAsNotConnectedWithANullIssue_When_TheCallerHasNoConnection()
    {
        var response = await Api.TrackerIssues(engineer).LookupRawAsync(world.Banking, "10042", null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var served = new ServedJson(ApiClient.Body(response));
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.Deserialize<TrackerIssueLookup>(response).State, Is.EqualTo(TrackerIssueAvailability.NOT_CONNECTED));
            Assert.That(served.NullNames(), Is.EqualTo(new[] { "issue" }), "required and null, not left out");
        });
    }

    [Test]
    public async Task Should_SearchAsUnavailable_When_TheProjectHasNoBinding()
    {
        var response = await Api.TrackerIssues(lead).SearchRawAsync(world.Payments, "rounding", null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        Assert.That(ApiClient.Deserialize<TrackerIssueSearch>(response).State, Is.EqualTo(TrackerIssueAvailability.UNAVAILABLE));
    }

    [TestCaseSource(nameof(Operations))]
    public async Task Should_Answer404WithNoBody_When_TheProjectIsAnotherClients(IssueCall call, string operation)
    {
        var response = await call(Api.TrackerIssues(outsider), world.Banking, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), $"{operation}: {response.Content}");
        Assert.That(ApiClient.Body(response), Is.Empty, "no existence oracle");
    }

    [Test]
    public async Task Should_Answer403NamingTheKey_When_AViewerFiles()
    {
        var response = await Api.TrackerIssues(viewer).FileRawAsync(world.Banking, IntegrationBodies.Issue("Rounding"), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
        var problem = ApiClient.Deserialize<Problem>(response);
        Assert.Multiple(() =>
        {
            Assert.That(problem.Detail, Is.EqualTo("You do not have permission to file defects in this project."));
            Assert.That(problem.Permission, Is.EqualTo("defect:create"));
            Assert.That(problem.Scope, Is.EqualTo(ProblemScope.PROJECT));
        });
    }

    [Test]
    public async Task Should_Answer400OnTitle_When_ItIsBlank()
    {
        var response = await Api.TrackerIssues(engineer).FileRawAsync(world.Banking, IntegrationBodies.Issue(" "), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.ErrorFields(response), Is.EqualTo(new[] { "title" }));
    }

    [Test]
    public async Task Should_Answer409TrackerNotConnected_When_TheFilerHasNoConnection()
    {
        var response = await Api.TrackerIssues(engineer).FileRawAsync(world.Banking, IntegrationBodies.Issue("Rounding"), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
        var problem = ApiClient.Deserialize<Problem>(response);
        Assert.Multiple(() =>
        {
            Assert.That(problem.Type, Is.EqualTo("tracker-not-connected"));
            Assert.That(problem.Title, Is.EqualTo("Connect your tracker account"));
        });
    }

    [Test]
    public async Task Should_Answer404_When_TheProjectHasNoBindingToFileInto()
    {
        var response = await Api.TrackerIssues(lead).FileRawAsync(world.Payments, IntegrationBodies.Issue("Rounding"), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
    }

    [Test]
    public async Task Should_Answer200WithTheIssueAlreadyFiled_When_TheKeyIsReplayed()
    {
        await Seed.TrackerIssueCreationAsync(
            world.Acme,
            world.Banking,
            new TrackerIssueCreationRow(binding, world.Engineer, "10042", "PAY-991", $"{IntegrationBodies.PublicHost}/browse/PAY-991", "key-1"),
            Cancellation);

        var response = await Api.TrackerIssues(engineer).FileRawAsync(world.Banking, IntegrationBodies.Issue("Rounding"), "key-1", Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var filed = ApiClient.Deserialize<TrackerIssueCreated>(response);
        Assert.Multiple(() =>
        {
            Assert.That(filed.Provider, Is.EqualTo(TrackerProvider.JIRA_CLOUD));
            Assert.That(filed.Id, Is.EqualTo("10042"));
            Assert.That(filed.Key, Is.EqualTo("PAY-991"));
            Assert.That(filed.Url, Is.EqualTo($"{IntegrationBodies.PublicHost}/browse/PAY-991"));
            Assert.That(filed.BindingId, Is.EqualTo(binding));
        });
    }
}

using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Tracker;

/// <summary>
/// <c>GET /issues/{key}/agent-context</c>: one read, and a scope the composite may not widen. Ports the Java
/// <c>tracker.AgentContextScopeTest</c> (plan 030 Q1).
/// </summary>
/// <remarks>One case is added: the anonymous <c>401</c>.</remarks>
[TestFixture]
[Category("BothBackends")]
public sealed class AgentContextScopeTests : BothBackendsTest
{
    private Guid company;
    private Guid atlas;
    private Guid beacon;
    private string lead = string.Empty;

    [SetUp]
    public async Task SeedTheProjects()
    {
        company = await Seed.TrackerCompanyAsync(Cancellation);
        atlas = await Seed.TrackerProjectAsync(company, "ACXA", "Atlas", Cancellation);
        beacon = await Seed.TrackerProjectAsync(company, "ACXB", "Beacon", Cancellation);
        var leadId = await Seed.TrackerMemberAsync(company, "Leonora Lead", RoleIds.TestLead, [atlas, beacon], Cancellation);
        lead = await IssuedSessionAsync(leadId, company);
    }

    private IssueFlow AtlasFlow => new(Api.Issues(lead), TrackerRows, company, atlas, Cancellation);

    private IssueFlow BeaconFlow => new(Api.Issues(lead), TrackerRows, company, beacon, Cancellation);

    [Test]
    public async Task Should_AssembleTheStoryTheEpicAndTheRepositories_When_ASubTasksContextIsRead()
    {
        await Api.ProjectRepositories(lead).AddAsync(
            atlas, ProjectRepositoryInputs.Northwind("acme-storefront", "npm ci && npm test"), HttpStatusCode.Created, Cancellation);
        var epic = await AtlasFlow.FiledAsync("Epic", "Checkout");
        var story = (await Api.Issues(lead).CreateAsync(
            (await AtlasFlow.BodyAsync("Story", "Guest checkout"))
                .With("parentKey", epic)
                .With("acceptanceCriteria", new[] { "A guest can pay without an account", "The receipt is emailed" }),
            Cancellation)).Key;
        var task = await AtlasFlow.FiledAsync("Sub-task", "Wire the payment intent", story);
        await Api.Issues(lead).UpdateAsync(epic, new CaseBody().With("description", "Let people buy without signing up first."), Cancellation);

        var context = await Api.Issues(lead).AgentContextAsync(task, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(context.Issue.Key, Is.EqualTo(task));
            Assert.That(context.Story?.Key, Is.EqualTo(story));
            Assert.That(context.Story?.AcceptanceCriteria.Select(criterion => criterion.Text),
                Is.EqualTo(new[] { "A guest can pay without an account", "The receipt is emailed" }));
            Assert.That(context.Story?.AcceptanceCriteria.Select(criterion => criterion.Done), Is.EqualTo(new[] { false, false }));
            Assert.That(context.Epic?.Key, Is.EqualTo(epic));
            Assert.That(context.Epic?.Goal, Is.EqualTo("Let people buy without signing up first."));
            Assert.That(context.Repositories.Select(repository => (repository.BuildCommand, repository.Primary)),
                Is.EqualTo(new[] { ("npm ci && npm test", true) }));
        });
    }

    [Test]
    public async Task Should_ServeReleaseAsAPresentNull_When_TheIssueTargetsNone()
    {
        var task = await AtlasFlow.FiledAsync("Task", "Wire the payment intent");

        var response = await Api.Issues(lead).AgentContextRawAsync(task, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var context = ApiClient.Deserialize<AgentTaskContext>(response);
        Assert.Multiple(() =>
        {
            Assert.That(new ServedJson(response.Content!).NamesAt("issue"), Does.Contain("release"));
            Assert.That(context.Issue.Release, Is.Null);
        });
    }

    [Test]
    public async Task Should_ServeNoStoryAndNoEpic_When_TheTaskHasNoParent()
    {
        var task = await AtlasFlow.FiledAsync("Task", "Standalone chore");

        var context = await Api.Issues(lead).AgentContextAsync(task, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(context.Story, Is.Null);
            Assert.That(context.Epic, Is.Null);
            Assert.That(context.SpecExcerpts, Is.Empty);
        });
    }

    [Test]
    public async Task Should_AnswerNothingFromAnotherProject_When_TheAssistantIsScopedToOne()
    {
        var atlasTask = await AtlasFlow.FiledAsync("Task", "Wire the payment intent");
        var beaconTask = await BeaconFlow.FiledAsync("Task", "Rotate the signing key");
        var scopedToAtlas = (await Api.Assistants(lead).ConnectAsync(
            new AssistantInput("claude-code", atlas), HttpStatusCode.Created, Cancellation)).Secret;

        var inside = await Api.Issues(scopedToAtlas).AgentContextRawAsync(atlasTask, Cancellation);
        var outside = await Api.Issues(scopedToAtlas).AgentContextRawAsync(beaconTask, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(inside.StatusCode, Is.EqualTo(HttpStatusCode.OK), inside.Content);
            Assert.That(outside.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), outside.Content);
        });
    }

    [Test]
    public async Task Should_Answer404_When_TheKeyIsUnknown()
    {
        var response = await Api.Issues(lead).AgentContextRawAsync("ACXA-99999", Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
    }

    [Test]
    public async Task Should_CarryTheSameIssueProjection_When_ComparedWithTheIssuesOwnRead()
    {
        var task = await AtlasFlow.FiledAsync("Task", "Wire the payment intent");

        var context = await Api.Issues(lead).AgentContextAsync(task, Cancellation);
        var direct = await Api.Issues(lead).GetAsync(task, Cancellation);

        Assert.That(context.Issue, Is.EqualTo(direct).UsingPropertiesComparer());
    }

    [Test]
    public async Task Should_Answer401_When_TheCallerIsAnonymous()
    {
        var response = await Api.Operations(string.Empty).SendRawAsync(Method.Get, "/api/v1/issues/ACXA-1/agent-context", Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }
}

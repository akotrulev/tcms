using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Tracker;

/// <summary>
/// The release operations over HTTP: routing, query binding, status codes and the permission split. <c>project:contribute</c> is the gate a
/// project member can fail here — an Automation Service credential does not hold it. Ports the Java
/// <c>tracker.release.ReleaseEndpointTest</c> (plan 030 Q2); <c>ReleaseReadinessTests</c> proves the arithmetic.
/// </summary>
/// <remarks>One case is added: the anonymous <c>401</c> of each of the eleven release and verification operations.</remarks>
[TestFixture]
public sealed class ReleaseEndpointTests : ApiTest
{
    private const string Unknown = "11111111-1111-4111-8111-111111111111";

    private Guid company;
    private Guid project;
    private string manager = string.Empty;
    private string engineer = string.Empty;
    private string robot = string.Empty;

    [SetUp]
    public async Task SeedTheProject()
    {
        company = await Seed.TrackerCompanyAsync(Cancellation);
        project = await Seed.TrackerProjectAsync(company, "REL", "Release Endpoints Project", Cancellation);
        var managerId = await Seed.TrackerMemberAsync(company, "Paula Manager", RoleIds.Manager, [project], Cancellation);
        var engineerId = await Seed.TrackerMemberAsync(company, "Erin Engineer", RoleIds.Member, [project], Cancellation);
        var robotId = await Seed.TrackerMemberAsync(company, "CI Robot", RoleIds.AutomationService, [project], Cancellation);
        manager = await IssuedSessionAsync(managerId, company);
        engineer = await IssuedSessionAsync(engineerId, company);
        robot = await IssuedSessionAsync(robotId, company);
    }

    private ReleaseClient Releases => Api.Releases(manager);

    private static CaseBody Version(string version) => new CaseBody().With("version", version);

    private Task<Guid> ReleaseOfAsync(string version) =>
        Seed.StackedReleaseAsync(company, project, version, null, DateTimeOffset.UnixEpoch.AddDays(20000), Cancellation);

    [Test]
    public async Task Should_Answer403NotFour04_When_AnAutomationCredentialReadsTheDeliveryPlan()
    {
        var release = await ReleaseOfAsync("2.4");
        var theirs = Api.Releases(robot);

        var listed = await theirs.ListRawAsync(project, Cancellation);
        var readiness = await theirs.ReadinessRawAsync(release, Cancellation);
        var roadmap = await theirs.RoadmapRawAsync(project, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(listed.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), listed.Content);
            Assert.That(readiness.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), readiness.Content);
            Assert.That(roadmap.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), roadmap.Content);
        });
    }

    [Test]
    public async Task Should_LeaveAbsentFieldsAloneAndReSort_When_AReleaseIsPatched()
    {
        var release = await ReleaseOfAsync("1.9");
        await ReleaseOfAsync("1.10");

        var described = await Releases.UpdateAsync(release, new CaseBody().With("description", "Only this"), Cancellation);
        var renamed = await Releases.UpdateAsync(release, Version("1.11"), Cancellation);

        var listed = await Releases.ListAsync(project, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(described.Version, Is.EqualTo("1.9"));
            Assert.That(described.Description, Is.EqualTo("Only this"));
            Assert.That(renamed.Description, Is.EqualTo("Only this"), "absent means leave it");
            Assert.That(listed.Select(summary => summary.Version), Is.EqualTo(new[] { "1.0.0", "1.10", "1.11" }), "Main's seeded 1.0.0 and the two");
        });
    }

    [Test]
    public async Task Should_Answer200WithTheSeededLaneAndNoEpics_When_TheRoadmapHasNothing()
    {
        var roadmap = await Releases.RoadmapAsync(project, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(roadmap.Lanes.Select(lane => lane.Stack.Name), Is.EqualTo(new[] { "Main" }));
            Assert.That(roadmap.Unscheduled, Is.Not.Null);
        });
    }

    [Test]
    public async Task Should_BindReleaseIdAndRefuseItWithUnscheduled_When_TheBacklogIsFiltered()
    {
        var release = (await ReleaseOfAsync("2.4")).ToString();
        var backlog = Api.Boards(manager);

        var filtered = await backlog.BacklogRawAsync(project, Cancellation, ("releaseId", release));
        var both = await backlog.BacklogRawAsync(project, Cancellation, ("releaseId", release), ("unscheduled", "true"));

        Assert.Multiple(() =>
        {
            Assert.That(filtered.StatusCode, Is.EqualTo(HttpStatusCode.OK), filtered.Content);
            Assert.That(both.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), both.Content);
            Assert.That(ApiClient.ErrorFields(both), Does.Contain("unscheduled"));
        });
    }

    [Test]
    public async Task Should_AnswerAFieldError_When_AnIssueTargetsAReleaseThatIsNotTheProjects()
    {
        var release = await ReleaseOfAsync("2.4");
        var type = (await Api.Workflows(manager).GetAsync(project, Cancellation)).Types[0].Id;
        var issues = Api.Issues(manager);

        var targeted = await issues.CreateRawAsync(
            IssueBodies.New(project, type, "Targeted").With("releaseId", release), null, Cancellation);
        var misfiled = await issues.CreateRawAsync(
            IssueBodies.New(project, type, "Misfiled").With("releaseId", Ids.NewId()), null, Cancellation);

        Assert.That(targeted.StatusCode, Is.EqualTo(HttpStatusCode.Created), targeted.Content);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.Deserialize<Issue>(targeted).Release?.Version, Is.EqualTo("2.4"));
            Assert.That(misfiled.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), misfiled.Content);
            Assert.That(ApiClient.ErrorFields(misfiled), Does.Contain("releaseId"));
        });
    }

    [TestCase(Method.Get, "/api/v1/projects/" + Unknown + "/releases")]
    [TestCase(Method.Get, "/api/v1/releases/" + Unknown)]
    [TestCase(Method.Patch, "/api/v1/releases/" + Unknown)]
    [TestCase(Method.Get, "/api/v1/releases/" + Unknown + "/readiness")]
    [TestCase(Method.Get, "/api/v1/projects/" + Unknown + "/roadmap")]
    [TestCase(Method.Get, "/api/v1/issues/REL-1/test-cases")]
    [TestCase(Method.Put, "/api/v1/issues/REL-1/test-cases")]
    [TestCase(Method.Get, "/api/v1/projects/" + Unknown + "/case-verifications")]
    public async Task Should_Answer401_When_TheCallerIsAnonymous(Method method, string path)
    {
        var response = await Api.Operations(string.Empty).SendRawAsync(method, path, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }
}

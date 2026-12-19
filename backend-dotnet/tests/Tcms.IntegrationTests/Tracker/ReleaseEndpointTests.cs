using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Tracker;

/// <summary>
/// The release operations over HTTP: routing, query binding, status codes and the permission split. <c>release:read</c> is the gate a
/// project member can fail here — an Automation Service credential does not hold it. Ports the Java
/// <c>tracker.release.ReleaseEndpointTest</c> (plan 030 Q2); <c>ReleaseReadinessTests</c> proves the arithmetic.
/// </summary>
/// <remarks>One case is added: the anonymous <c>401</c> of each of the eleven release and verification operations.</remarks>
[TestFixture]
[Category("BothBackends")]
public sealed class ReleaseEndpointTests : BothBackendsTest
{
    private const string Unknown = "11111111-1111-4111-8111-111111111111";

    private Guid project;
    private string manager = string.Empty;
    private string engineer = string.Empty;
    private string robot = string.Empty;

    [SetUp]
    public async Task SeedTheProject()
    {
        var company = await Seed.TrackerCompanyAsync(Cancellation);
        project = await Seed.TrackerProjectAsync(company, "REL", "Release Endpoints Project", Cancellation);
        var managerId = await Seed.TrackerMemberAsync(company, "Paula Manager", RoleIds.ProjectManager, [project], Cancellation);
        var engineerId = await Seed.TrackerMemberAsync(company, "Erin Engineer", RoleIds.TestEngineer, [project], Cancellation);
        var robotId = await Seed.TrackerMemberAsync(company, "CI Robot", RoleIds.AutomationService, [project], Cancellation);
        manager = await IssuedSessionAsync(managerId, company);
        engineer = await IssuedSessionAsync(engineerId, company);
        robot = await IssuedSessionAsync(robotId, company);
    }

    private ReleaseClient Releases => Api.Releases(manager);

    private static CaseBody Version(string version) => new CaseBody().With("version", version);

    [Test]
    public async Task Should_Answer201AndListItNotTested_When_AReleaseIsCreated()
    {
        var body = Version("2.4").With("description", "Checkout rebuild").With("targetDate", "2026-09-18");

        var created = await Releases.CreateRawAsync(project, body, Cancellation);

        Assert.That(created.StatusCode, Is.EqualTo(HttpStatusCode.Created), created.Content);
        var release = ApiClient.Deserialize<Release>(created);
        var listed = (await Releases.ListAsync(project, Cancellation))[0];
        var read = await Releases.GetAsync(release.Id, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.Header(created, "Location"), Is.Not.Null);
            Assert.That(release.Version, Is.EqualTo("2.4"));
            Assert.That(release.Status, Is.EqualTo(ReleaseStatus.PLANNED));
            Assert.That(release.ReleasedAt, Is.Null);
            Assert.That(listed.Version, Is.EqualTo("2.4"));
            Assert.That(listed.Readiness.Verdict, Is.EqualTo(ReleaseVerdict.NOT_TESTED));
            Assert.That(listed.Readiness.HasRun, Is.False);
            Assert.That(listed.Readiness.CasesFailed, Is.Null, "absent rather than zero");
            Assert.That(read.Description, Is.EqualTo("Checkout rebuild"));
        });
    }

    [Test]
    public async Task Should_Answer400Naming_TheVersion_And409_When_ItIsBlankOrTaken()
    {
        var blank = await Releases.CreateRawAsync(project, Version("   "), Cancellation);
        var first = await Releases.CreateRawAsync(project, Version("2.4"), Cancellation);

        var again = await Releases.CreateRawAsync(project, Version("2.4"), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(blank.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), blank.Content);
            Assert.That(ApiClient.ErrorFields(blank), Does.Contain("version"));
            Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.Created), first.Content);
            Assert.That(again.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), again.Content);
        });
    }

    [Test]
    public async Task Should_LetATestEngineerReadAndNotWrite_When_TheyAskForReleases()
    {
        var release = await Releases.CreateVersionAsync(project, "2.4", Cancellation);
        var theirs = Api.Releases(engineer);

        var listed = await theirs.ListRawAsync(project, Cancellation);
        var readiness = await theirs.ReadinessRawAsync(release, Cancellation);
        var created = await theirs.CreateRawAsync(project, Version("9.9"), Cancellation);
        var published = await theirs.PublishRawAsync(release, Cancellation);
        var deleted = await theirs.DeleteRawAsync(release, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(listed.StatusCode, Is.EqualTo(HttpStatusCode.OK), listed.Content);
            Assert.That(readiness.StatusCode, Is.EqualTo(HttpStatusCode.OK), readiness.Content);
            Assert.That(created.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), created.Content);
            Assert.That(published.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), published.Content);
            Assert.That(deleted.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), deleted.Content);
        });
    }

    [Test]
    public async Task Should_Answer403NotFour04_When_AnAutomationCredentialReadsTheDeliveryPlan()
    {
        var release = await Releases.CreateVersionAsync(project, "2.4", Cancellation);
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
        var release = await Releases.CreateVersionAsync(project, "1.9", Cancellation);
        await Releases.CreateVersionAsync(project, "1.10", Cancellation);

        var described = await Releases.UpdateAsync(release, new CaseBody().With("description", "Only this"), Cancellation);
        var renamed = await Releases.UpdateAsync(release, Version("1.11"), Cancellation);

        var listed = await Releases.ListAsync(project, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(described.Version, Is.EqualTo("1.9"));
            Assert.That(described.Description, Is.EqualTo("Only this"));
            Assert.That(renamed.Description, Is.EqualTo("Only this"), "absent means leave it");
            Assert.That(listed.Select(summary => summary.Version), Is.EqualTo(new[] { "1.10", "1.11" }));
        });
    }

    [Test]
    public async Task Should_Answer200Then204_When_AReleaseIsPublishedAndDeleted()
    {
        var release = await Releases.CreateVersionAsync(project, "2.4", Cancellation);

        var published = await Releases.PublishAsync(release, Cancellation);
        var deleted = await Releases.DeleteRawAsync(release, Cancellation);
        var gone = await Releases.GetRawAsync(release, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(published.Status, Is.EqualTo(ReleaseStatus.RELEASED));
            Assert.That(published.ReleasedAt, Is.Not.Null);
            Assert.That(deleted.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), deleted.Content);
            Assert.That(gone.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), gone.Content);
        });
    }

    [Test]
    public async Task Should_Answer200WithTwoEmptyArrays_When_TheRoadmapHasNothing()
    {
        var roadmap = await Releases.RoadmapAsync(project, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(roadmap.Releases, Is.Empty);
            Assert.That(roadmap.Unscheduled, Is.Not.Null);
        });
    }

    [Test]
    public async Task Should_BindReleaseIdAndRefuseItWithUnscheduled_When_TheBacklogIsFiltered()
    {
        var release = (await Releases.CreateVersionAsync(project, "2.4", Cancellation)).ToString();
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
        var release = await Releases.CreateVersionAsync(project, "2.4", Cancellation);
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
    [TestCase(Method.Post, "/api/v1/projects/" + Unknown + "/releases")]
    [TestCase(Method.Get, "/api/v1/releases/" + Unknown)]
    [TestCase(Method.Patch, "/api/v1/releases/" + Unknown)]
    [TestCase(Method.Delete, "/api/v1/releases/" + Unknown)]
    [TestCase(Method.Post, "/api/v1/releases/" + Unknown + "/publish")]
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

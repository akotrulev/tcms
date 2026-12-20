using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Stacks;

/// <summary>
/// AC24 of <c>docs/specs/2026-12-20-stacks-and-open-releases-design.md</c>: no stack, release or issue of another company, or of a project
/// the caller holds no grant on, can be read or changed — <c>404</c>, cell by cell (TP-077, TP-080). Every cell is red on
/// <c>501 not-implemented</c> until its task: the stack and release operations until B2, the two include operations until B3
/// (<c>Category</c> names the task). Another project's <c>stackId</c> inside an issue is <c>400</c> on the field in the contract
/// (<c>createIssue</c>), not the test plan's 404; its repository twin is in <see cref="RepositoryStackTests"/>.
/// </summary>
[TestFixture]
public sealed class ReleaseIsolationTests : StacksTest
{
    private static readonly TestCaseData[] StackAndReleaseCells =
    [
        .. from actor in new[] { "Outsider", "NoGrant" }
           from operation in ForeignReach.StackAndReleaseOperations
           select new TestCaseData(actor, operation).SetArgDisplayNames(actor, operation),
    ];

    private static readonly TestCaseData[] IssueCells =
    [
        .. from actor in new[] { "Outsider", "NoGrant" }
           from operation in ForeignReach.IssueOperations
           select new TestCaseData(actor, operation).SetArgDisplayNames(actor, operation),
    ];

    [TestCaseSource(nameof(StackAndReleaseCells))]
    [Category("AC24"), Category("TP-077"), Category("B2")]
    public async Task Should_Answer404AndChangeNothing_When_TheCallerCannotSeeTheProject(string actor, string operation)
    {
        var reach = new ForeignReach(Api, World, "STK-1", Cancellation);
        var before = await StackRows.OpenReleaseCountsAsync(World.Company, World.Project, Cancellation);

        var response = await reach.AskAsync(operation, Actor(actor).Token);

        var after = await StackRows.OpenReleaseCountsAsync(World.Company, World.Project, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
            Assert.That(after, Is.EqualTo(before));
        });
    }

    [TestCaseSource(nameof(IssueCells))]
    [Category("AC24"), Category("TP-077"), Category("B3")]
    public async Task Should_Answer404AndChangeNothing_When_TheCallerCannotSeeTheIssue(string actor, string operation)
    {
        var backend = await Flow.StackAsync("Backend", "2.4.0");
        var key = await Flow.TargetingStoryAsync("Not yours", backend);
        var reach = new ForeignReach(Api, World, key, Cancellation);

        var response = await reach.AskAsync(operation, Actor(actor).Token);

        var placement = await StackRows.PlacementAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
            Assert.That(placement.IncludedAt, Is.Null);
            Assert.That(placement.ReleaseId, Is.EqualTo(backend.Release));
        });
    }

    [Test, Category("AC24"), Category("TP-077"), Category("B3")]
    public async Task Should_Answer400OnStackId_When_AnIssueIsCreatedOrEditedWithAnotherCompanysStack()
    {
        var key = await Flow.StoryAsync("Mine");
        var issues = Api.Issues(World.Manager.Token);
        var body = await Flow.BodyAsync("Story", "Wants an Umbra stack");

        var created = await issues.CreateRawAsync(body.With("stackId", World.UmbraMain), null, Cancellation);
        var edited = await issues.UpdateRawAsync(key, new CaseBody().With("stackId", World.UmbraMain), Cancellation);

        var placement = await StackRows.PlacementAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(created.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), created.Content);
            Assert.That(ApiClient.ErrorFields(created), Does.Contain("stackId"));
            Assert.That(edited.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), edited.Content);
            Assert.That(ApiClient.ErrorFields(edited), Does.Contain("stackId"));
            Assert.That(placement.StackId, Is.Null);
        });
    }

    [Test, Category("AC24"), Category("TP-080"), Category("B2")]
    public async Task Should_ListOnlyTheCallersOwnStacksAndCounts_When_TwoCompaniesHoldProjectsWithOneKey()
    {
        await Flow.TaggedStoryAsync("Acme's only tagged issue", World.Main);

        var acme = await Api.Stacks(World.Manager.Token).ListAsync(World.Project, false, Cancellation);
        var umbra = await Api.Stacks(World.Outsider.Token).ListAsync(World.UmbraProject, false, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(acme.Select(stack => stack.Id), Is.EqualTo(new[] { World.Main }));
            Assert.That(acme.Single().IssueCount, Is.EqualTo(1));
            Assert.That(acme.Single().OpenRelease?.Id, Is.EqualTo(World.MainRelease));
            Assert.That(umbra.Select(stack => stack.Id), Is.EqualTo(new[] { World.UmbraMain }));
            Assert.That(umbra.Single().IssueCount, Is.Zero);
            Assert.That(umbra.Single().OpenRelease?.Id, Is.EqualTo(World.UmbraMainRelease));
        });
    }

    [Test, Category("AC24"), Category("TP-080"), Category("B2")]
    public async Task Should_KeepAnotherCompanysStackOutOfTheAuditTrail_When_AStackIsRenamed()
    {
        await ManagerStacks.UpdateAsync(World.Main, new CaseBody().With("name", "Core"), HttpStatusCode.OK, Cancellation);

        var acme = await StackRows.AuditEventsAboutAsync(World.Company, World.Main, Cancellation);
        var leaked = await StackRows.AuditEventsAboutAsync(World.UmbraCompany, World.Main, Cancellation);
        var umbra = await StackRows.AuditEventsAboutAsync(World.UmbraCompany, World.UmbraMain, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(acme, Is.GreaterThan(0));
            Assert.That(leaked, Is.Zero, "Acme's stack id is in none of Umbra's rows");
            Assert.That(umbra, Is.Zero, "Umbra's stack was not touched");
        });
    }
}

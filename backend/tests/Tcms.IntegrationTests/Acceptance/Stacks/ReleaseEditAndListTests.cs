using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Stacks;

/// <summary>
/// AC11 and AC17 of <c>docs/specs/2026-12-20-stacks-and-open-releases-design.md</c>: editing a stack's open release and listing every
/// stack's releases (TP-034, TP-040–TP-043, TP-069). A description edit is allowed on a cut or closed release (the contract's
/// <c>updateRelease</c> text; OQ5), while version and target date are <c>422 release-frozen</c>. Whether an archived stack's releases are
/// listed (OQ13) follows the contract: they are, last. The create, delete and publish arms of TP-034 are not red: B1 removed those
/// operations, so they pass today and stay as the guard (OQ12 records the code seen).
/// </summary>
[TestFixture]
public sealed class ReleaseEditAndListTests : StacksTest
{
    private static readonly DateTimeOffset LastYear = new(2025, 6, 1, 9, 0, 0, TimeSpan.Zero);

    [Test, Category("AC11"), Category("TP-040")]
    public async Task Should_EditVersionDateAndDescription_When_AMemberEditsTheOpenRelease()
    {
        var backend = await Flow.StackAsync("Backend", "2.4.0", new DateOnly(2027, 3, 1));
        var releases = Api.Releases(World.Member.Token);

        var described = await releases.UpdateAsync(backend.Release, new CaseBody().With("description", "Card payments"), Cancellation);
        var dated = await releases.UpdateAsync(backend.Release, new CaseBody().With("targetDate", "2027-04-15"), Cancellation);
        var renamed = await releases.UpdateAsync(backend.Release, new CaseBody().With("version", "2.5.0"), Cancellation);

        var read = await releases.GetAsync(backend.Release, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(described.Version, Is.EqualTo("2.4.0"), "absent fields are left alone");
            Assert.That(described.TargetDate?.Date, Is.EqualTo(new DateTime(2027, 3, 1)));
            Assert.That(dated.Description, Is.EqualTo("Card payments"));
            Assert.That(dated.TargetDate?.Date, Is.EqualTo(new DateTime(2027, 4, 15)));
            Assert.That(renamed.Version, Is.EqualTo("2.5.0"));
            Assert.That((read.Version, read.Description), Is.EqualTo(("2.5.0", "Card payments")));
        });
    }

    [Test, Category("AC11"), Category("TP-040")]
    public async Task Should_ClearTheDate_When_ANullTargetDateIsSent()
    {
        var backend = await Flow.StackAsync("Backend", "2.4.0", new DateOnly(2027, 3, 1));

        var cleared = await Api.Releases(World.Member.Token).UpdateAsync(backend.Release, new CaseBody().With("targetDate", null), Cancellation);

        Assert.That(cleared.TargetDate, Is.Null);
    }

    [Test, Category("AC11"), Category("TP-041")]
    public async Task Should_Answer409NamingTheVersion_When_TheStackAlreadyHasIt()
    {
        var backend = await Flow.StackAsync("Backend", "2.5.0");
        await Seed.ClosedReleaseRowAsync(World.Company, World.Project, backend.Stack, "2.4.0", LastYear, LastYear.AddDays(2), Cancellation);

        var response = await Api.Releases(World.Member.Token).UpdateRawAsync(backend.Release, new CaseBody().With("version", "2.4.0"), Cancellation);

        var problem = ApiClient.Deserialize<Problem>(response);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
            Assert.That(problem.Type, Is.EqualTo("release-version-taken"));
            Assert.That(problem.Detail, Does.Contain("2.4.0"));
        });
    }

    [Test, Category("AC11"), Category("TP-041")]
    public async Task Should_Answer409_When_TheVersionDiffersFromATakenOneOnlyInCapitals()
    {
        var backend = await Flow.StackAsync("Backend", "v4.0");
        await Seed.ClosedReleaseRowAsync(World.Company, World.Project, backend.Stack, "v3.0", LastYear, LastYear.AddDays(2), Cancellation);

        var response = await Api.Releases(World.Member.Token).UpdateRawAsync(backend.Release, new CaseBody().With("version", "V3.0"), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
            Assert.That(ApiClient.Deserialize<Problem>(response).Type, Is.EqualTo("release-version-taken"));
        });
    }

    [Test, Category("AC11"), Category("TP-041")]
    public async Task Should_AcceptTheVersion_When_OnlyAnotherStackHasIt()
    {
        var backend = await Flow.StackAsync("Backend", "2.5.0");
        await Flow.StackAsync("Frontend", "2.4.0");

        var renamed = await Api.Releases(World.Member.Token).UpdateAsync(backend.Release, new CaseBody().With("version", "2.4.0"), Cancellation);

        Assert.That(renamed.Version, Is.EqualTo("2.4.0"));
    }

    [TestCase("v2.5.0")]
    [TestCase("V2.5.0")]
    [Category("AC11"), Category("TP-041")]
    public async Task Should_AcceptTheVersion_When_ItIsTheReleasesOwnOrChangesOnlyItsCase(string version)
    {
        var backend = await Flow.StackAsync("Backend", "v2.5.0");

        var kept = await Api.Releases(World.Member.Token).UpdateAsync(backend.Release, new CaseBody().With("version", version), Cancellation);

        Assert.That(kept.Version, Is.EqualTo(version));
    }

    [TestCase("version", "2.9.9")]
    [TestCase("targetDate", "2027-05-01")]
    [Category("AC11"), Category("TP-042")]
    public async Task Should_Answer422AndChangeNothing_When_TheReleaseIsCut(string field, string value)
    {
        var backend = await Flow.StackAsync("Backend", "2.5.0");
        var cut = await Seed.CutReleaseRowAsync(World.Company, World.Project, backend.Stack, "2.4.0", LastYear, Cancellation);

        var response = await Api.Releases(World.Member.Token).UpdateRawAsync(cut, new CaseBody().With(field, value), Cancellation);

        var read = await Api.Releases(World.Member.Token).GetAsync(cut, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.UnprocessableEntity), response.Content);
            Assert.That(ApiClient.Deserialize<Problem>(response).Type, Is.EqualTo("release-frozen"));
            Assert.That(read.Version, Is.EqualTo("2.4.0"));
            Assert.That(read.TargetDate, Is.Null);
        });
    }

    [TestCase("version", "2.9.9")]
    [TestCase("targetDate", "2027-05-01")]
    [Category("AC11"), Category("TP-042")]
    public async Task Should_Answer422AndChangeNothing_When_TheReleaseIsClosed(string field, string value)
    {
        var backend = await Flow.StackAsync("Backend", "2.5.0");
        var closed = await Seed.ClosedReleaseRowAsync(World.Company, World.Project, backend.Stack, "2.4.0", LastYear, LastYear.AddDays(2), Cancellation);

        var response = await Api.Releases(World.Member.Token).UpdateRawAsync(closed, new CaseBody().With(field, value), Cancellation);

        var read = await Api.Releases(World.Member.Token).GetAsync(closed, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.UnprocessableEntity), response.Content);
            Assert.That(ApiClient.Deserialize<Problem>(response).Type, Is.EqualTo("release-frozen"));
            Assert.That(read.Version, Is.EqualTo("2.4.0"));
        });
    }

    [Test, Category("AC11"), Category("TP-042")]
    public async Task Should_AcceptTheDescription_When_TheReleaseIsClosed()
    {
        var backend = await Flow.StackAsync("Backend", "2.5.0");
        var closed = await Seed.ClosedReleaseRowAsync(World.Company, World.Project, backend.Stack, "2.4.0", LastYear, LastYear.AddDays(2), Cancellation);

        var described = await Api.Releases(World.Member.Token).UpdateAsync(closed, new CaseBody().With("description", "Shipped as planned"), Cancellation);

        Assert.That(described.Description, Is.EqualTo("Shipped as planned"), "OQ5: prose is editable after the cut, by the contract");
    }

    [TestCase("Manager")]
    [TestCase("Member")]
    [TestCase("MemberAssistant")]
    [Category("AC11"), Category("TP-043")]
    public async Task Should_EditTheRelease_When_TheCallerHoldsProjectContribute(string actor)
    {
        var backend = await Flow.StackAsync("Backend", "2.4.0");

        var response = await Api.Releases(Actor(actor).Token).UpdateRawAsync(backend.Release, new CaseBody().With("description", "Edited"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
    }

    [Test, Category("AC11"), Category("TP-043")]
    public async Task Should_Answer403AndChangeNothing_When_ACiCredentialEditsTheRelease()
    {
        var backend = await Flow.StackAsync("Backend", "2.4.0");

        var response = await Api.Releases(World.Ci.Token).UpdateRawAsync(backend.Release, new CaseBody().With("description", "Edited"), Cancellation);

        var read = await Api.Releases(World.Manager.Token).GetAsync(backend.Release, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
            Assert.That(read.Description, Is.Null);
        });
    }

    [Test, Category("AC11"), Category("AC24"), Category("TP-043")]
    public async Task Should_Answer404_When_TheReleaseBelongsToAnotherCompany()
    {
        var response = await Api.Releases(World.Manager.Token).UpdateRawAsync(World.UmbraMainRelease, new CaseBody().With("description", "Edited"), Cancellation);

        var umbra = await StackRows.OpenReleaseCountsAsync(World.UmbraCompany, World.UmbraProject, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
            Assert.That(umbra, Is.EqualTo(new[] { new StackOpenCount("Main", false, 1) }));
        });
    }

    [Test, Category("AC17"), Category("TP-069")]
    public async Task Should_ListByStackPositionThenOpenCutClosedNewestFirst_When_AProjectHoldsAllThree()
    {
        var backend = await Flow.StackAsync("Backend", "3.0.0");
        await Seed.CutReleaseRowAsync(World.Company, World.Project, backend.Stack, "2.11.0", LastYear.AddDays(20), Cancellation);
        await Seed.ClosedReleaseRowAsync(World.Company, World.Project, backend.Stack, "2.10.0", LastYear.AddDays(10), LastYear.AddDays(12), Cancellation);
        await Seed.ClosedReleaseRowAsync(World.Company, World.Project, backend.Stack, "2.5.0", LastYear, LastYear.AddDays(2), Cancellation);
        await Flow.StackAsync("Frontend", "1.1.0");

        var listed = await Api.Releases(World.Member.Token).ListAsync(World.Project, Cancellation);

        Assert.That(
            listed.Select(release => $"{release.StackName} {release.Version} {release.Status}"),
            Is.EqualTo(new[]
            {
                "Main 1.0.0 OPEN",
                "Backend 3.0.0 OPEN",
                "Backend 2.11.0 CUT",
                "Backend 2.10.0 CLOSED",
                "Backend 2.5.0 CLOSED",
                "Frontend 1.1.0 OPEN",
            }));
    }

    [Test, Category("AC17"), Category("AC14"), Category("TP-069")]
    public async Task Should_ListAnArchivedStacksReleasesLast_When_TheStackIsArchived()
    {
        await Flow.StackAsync("Backend", "3.0.0");
        var legacy = await Flow.ArchivedStackAsync("Legacy");
        await Seed.ClosedReleaseRowAsync(World.Company, World.Project, legacy, "0.9.0", LastYear, LastYear.AddDays(2), Cancellation);

        var listed = await Api.Releases(World.Member.Token).ListAsync(World.Project, Cancellation);

        Assert.That(
            listed.Select(release => $"{release.StackName} {release.Version} {release.Status}"),
            Is.EqualTo(new[] { "Main 1.0.0 OPEN", "Backend 3.0.0 OPEN", "Legacy 0.9.0 CLOSED" }));
    }

    [Test, Category("AC17"), Category("TP-069")]
    public async Task Should_NarrowTheList_When_StackIdAndStatusAreGiven()
    {
        var backend = await Flow.StackAsync("Backend", "3.0.0");
        await Seed.CutReleaseRowAsync(World.Company, World.Project, backend.Stack, "2.11.0", LastYear.AddDays(20), Cancellation);
        await Seed.ClosedReleaseRowAsync(World.Company, World.Project, backend.Stack, "2.10.0", LastYear.AddDays(10), LastYear.AddDays(12), Cancellation);
        await Seed.ClosedReleaseRowAsync(World.Company, World.Project, backend.Stack, "2.5.0", LastYear, LastYear.AddDays(2), Cancellation);
        var releases = Api.Releases(World.Member.Token);
        var stack = ("stackId", backend.Stack.ToString("D"));

        var byStack = await releases.ListAsync(World.Project, Cancellation, stack);
        var byStatus = await releases.ListAsync(World.Project, Cancellation, ("status", "CLOSED"));
        var both = await releases.ListAsync(World.Project, Cancellation, stack, ("status", "CLOSED"));

        Assert.Multiple(() =>
        {
            Assert.That(byStack.Select(release => release.Version), Is.EqualTo(new[] { "3.0.0", "2.11.0", "2.10.0", "2.5.0" }));
            Assert.That(byStatus.Select(release => release.Version), Is.EqualTo(new[] { "2.10.0", "2.5.0" }));
            Assert.That(both.Select(release => release.Version), Is.EqualTo(new[] { "2.10.0", "2.5.0" }));
        });
    }

    [Test, Category("AC17"), Category("AC24"), Category("TP-069")]
    public async Task Should_Answer404_When_TheStackFilterNamesAnotherCompanysStack()
    {
        var response = await Api.Releases(World.Member.Token).ListRawAsync(World.Project, Cancellation, ("stackId", World.UmbraMain.ToString("D")));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
    }

    [Test, Category("AC17"), Category("TP-034")]
    public async Task Should_RefuseToCreateAReleaseAndMakeNone_When_AReleaseIsPostedToTheProject()
    {
        var before = await StackRows.ReleaseCountOfProjectAsync(World.Company, World.Project, Cancellation);

        var response = await Api.Operations(World.Manager.Token).SendRawAsync(Method.Post, $"/api/v1/projects/{World.Project:D}/releases", Cancellation);

        var after = await StackRows.ReleaseCountOfProjectAsync(World.Company, World.Project, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That((int)response.StatusCode, Is.GreaterThanOrEqualTo(400), "refused, never 2xx");
            Assert.That(after, Is.EqualTo(before));
        });
    }

    [Test, Category("AC17"), Category("TP-034")]
    public async Task Should_RefuseToDeleteAReleaseAndKeepIt_When_ADeleteIsSent()
    {
        var response = await Api.Operations(World.Manager.Token).SendRawAsync(Method.Delete, $"/api/v1/releases/{World.MainRelease:D}", Cancellation);

        var release = await Api.Releases(World.Manager.Token).GetAsync(World.MainRelease, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That((int)response.StatusCode, Is.GreaterThanOrEqualTo(400), "refused, never 2xx");
            Assert.That(release.Version, Is.EqualTo("1.0.0"));
        });
    }

    [Test, Category("AC17"), Category("TP-034")]
    public async Task Should_RefuseToPublishAReleaseAndLeaveItOpen_When_APublishIsSent()
    {
        var response = await Api.Operations(World.Manager.Token).SendRawAsync(Method.Post, $"/api/v1/releases/{World.MainRelease:D}/publish", Cancellation);

        var release = await Api.Releases(World.Manager.Token).GetAsync(World.MainRelease, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That((int)response.StatusCode, Is.GreaterThanOrEqualTo(400), "refused, never 2xx");
            Assert.That(release.Status, Is.EqualTo(ReleaseStatus.OPEN));
        });
    }
}

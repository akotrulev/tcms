using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Stacks;

/// <summary>
/// AC5 of <c>docs/specs/2026-12-20-stacks-and-open-releases-design.md</c>: every active stack has exactly one open release and an
/// archived one has none, after each operation and when requests race (TP-016–TP-019, TP-021). The index holds "at most one"; "at least
/// one" is the service's, so each test reads the count by SQL. Every test is red on <c>501 not-implemented</c> until B2, except the
/// target arm of the race, which needs B3.
/// </summary>
[TestFixture]
public sealed class OpenReleaseInvariantTests : StacksTest
{
    [Test, Category("AC5"), Category("TP-016")]
    public async Task Should_HoldOneOpenReleasePerStack_When_AStackIsAdded()
    {
        await ManagerStacks.CreateAsync(World.Project, new CaseBody().With("name", "Backend"), null, HttpStatusCode.Created, Cancellation);

        var counts = await StackRows.OpenReleaseCountsAsync(World.Company, World.Project, Cancellation);

        Assert.That(counts, Is.EqualTo(new[] { new StackOpenCount("Backend", false, 1), new StackOpenCount("Main", false, 1) }));
    }

    [Test, Category("AC5"), Category("TP-016")]
    public async Task Should_HoldOneOpenReleasePerStack_When_AStackIsRenamed()
    {
        await ManagerStacks.UpdateAsync(World.Main, new CaseBody().With("name", "Core"), HttpStatusCode.OK, Cancellation);

        var counts = await StackRows.OpenReleaseCountsAsync(World.Company, World.Project, Cancellation);

        Assert.That(counts, Is.EqualTo(new[] { new StackOpenCount("Core", false, 1) }));
    }

    [Test, Category("AC5"), Category("TP-016")]
    public async Task Should_HoldOneOpenReleasePerStack_When_TheStacksAreReordered()
    {
        var backend = await Flow.StackAsync("Backend");

        var response = await ManagerStacks.ReorderRawAsync(World.Project, [backend.Stack, World.Main], Cancellation);

        var counts = await StackRows.OpenReleaseCountsAsync(World.Company, World.Project, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            Assert.That(counts, Is.EqualTo(new[] { new StackOpenCount("Backend", false, 1), new StackOpenCount("Main", false, 1) }));
        });
    }

    [Test, Category("AC5"), Category("TP-016")]
    public async Task Should_HoldNoOpenReleaseForTheArchivedStack_When_AStackIsArchived()
    {
        var backend = await Flow.StackAsync("Backend");

        await ManagerStacks.ArchiveAsync(backend.Stack, HttpStatusCode.OK, Cancellation);

        var counts = await StackRows.OpenReleaseCountsAsync(World.Company, World.Project, Cancellation);
        Assert.That(counts, Is.EqualTo(new[] { new StackOpenCount("Backend", true, 0), new StackOpenCount("Main", false, 1) }));
    }

    [Test, Category("AC5"), Category("TP-016")]
    public async Task Should_HoldOneOpenReleasePerStack_When_AStackIsUnarchived()
    {
        var legacy = await Flow.ArchivedStackAsync("Legacy");

        await ManagerStacks.UnarchiveAsync(legacy, HttpStatusCode.OK, Cancellation);

        var counts = await StackRows.OpenReleaseCountsAsync(World.Company, World.Project, Cancellation);
        Assert.That(counts, Is.EqualTo(new[] { new StackOpenCount("Legacy", false, 1), new StackOpenCount("Main", false, 1) }));
    }

    [Test, Category("AC5"), Category("TP-016")]
    public async Task Should_LeaveTheOtherStacksOpenReleaseAlone_When_AStackIsDeleted()
    {
        var backend = await Flow.StackAsync("Backend");

        var response = await ManagerStacks.DeleteRawAsync(backend.Stack, Cancellation);

        var counts = await StackRows.OpenReleaseCountsAsync(World.Company, World.Project, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), response.Content);
            Assert.That(counts, Is.EqualTo(new[] { new StackOpenCount("Main", false, 1) }));
        });
    }

    [Test, Category("AC5"), Category("TP-017")]
    public async Task Should_GiveEachStackItsOwnOpenRelease_When_TwoStacksAreAddedAtOnce()
    {
        var backend = ManagerStacks.CreateRawAsync(World.Project, new CaseBody().With("name", "Backend"), null, Cancellation);
        var frontend = ManagerStacks.CreateRawAsync(World.Project, new CaseBody().With("name", "Frontend"), null, Cancellation);

        var answers = await Task.WhenAll(backend, frontend);

        var counts = await StackRows.OpenReleaseCountsAsync(World.Company, World.Project, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(answers.Select(answer => answer.StatusCode), Is.All.EqualTo(HttpStatusCode.Created));
            Assert.That(
                counts,
                Is.EqualTo(new[]
                {
                    new StackOpenCount("Backend", false, 1), new StackOpenCount("Frontend", false, 1), new StackOpenCount("Main", false, 1),
                }));
        });
    }

    [Test, Category("AC5"), Category("AC15"), Category("TP-018")]
    public async Task Should_OpenExactlyOneRelease_When_TwoRequestsUnarchiveOneStack()
    {
        var legacy = await Flow.ArchivedStackAsync("Legacy");
        var first = ManagerStacks.UnarchiveRawAsync(legacy, Cancellation);
        var second = ManagerStacks.UnarchiveRawAsync(legacy, Cancellation);

        var answers = await Task.WhenAll(first, second);

        var counts = await StackRows.OpenReleaseCountsAsync(World.Company, World.Project, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(answers.Select(answer => answer.StatusCode), Is.All.EqualTo(HttpStatusCode.OK), "an active stack answers 200 unchanged");
            Assert.That(counts.Single(count => count.Name == "Legacy"), Is.EqualTo(new StackOpenCount("Legacy", false, 1)));
        });
    }

    [Test, Category("AC5"), Category("AC14"), Category("TP-019")]
    public async Task Should_ArchiveOrTarget_NeverBoth_When_AnArchiveRacesAMemberTargetingTheOpenRelease()
    {
        var backend = await Flow.StackAsync("Backend", "2.4.0");
        var key = await Flow.TaggedStoryAsync("Races the archive", backend.Stack);
        var archive = ManagerStacks.ArchiveRawAsync(backend.Stack, Cancellation);
        var target = Api.Issues(World.Member.Token).UpdateRawAsync(key, new CaseBody().With("release", "TARGET"), Cancellation);

        var answers = await Task.WhenAll(archive, target);

        var placement = await StackRows.PlacementAsync(World.Company, key, Cancellation);
        var counts = await StackRows.OpenReleaseCountsAsync(World.Company, World.Project, Cancellation);
        var archived = answers[0].StatusCode == HttpStatusCode.OK;
        var targeting = placement.ReleaseId == backend.Release;
        Assert.Multiple(() =>
        {
            Assert.That(answers.Select(answer => answer.StatusCode), Has.None.EqualTo(HttpStatusCode.InternalServerError));
            Assert.That(archived, Is.Not.EqualTo(targeting), "exactly one of: the stack was archived, the issue targets its open release");
            Assert.That(counts.Single(count => count.Name == "Backend").OpenReleases, Is.EqualTo(Convert.ToInt64(!archived)));
        });
    }

    [Test, Category("AC5"), Category("AC24"), Category("TP-021")]
    public async Task Should_ChangeNothing_When_AnotherCompanysStackIsRenamedArchivedUnarchivedAndDeleted()
    {
        var rename = await ManagerStacks.UpdateRawAsync(World.UmbraMain, new CaseBody().With("name", "Stolen"), Cancellation);
        var archive = await ManagerStacks.ArchiveRawAsync(World.UmbraMain, Cancellation);
        var unarchive = await ManagerStacks.UnarchiveRawAsync(World.UmbraMain, Cancellation);
        var delete = await ManagerStacks.DeleteRawAsync(World.UmbraMain, Cancellation);

        var umbra = await StackRows.OpenReleaseCountsAsync(World.UmbraCompany, World.UmbraProject, Cancellation);
        var acme = await StackRows.OpenReleaseCountsAsync(World.Company, World.Project, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(
                new[] { rename.StatusCode, archive.StatusCode, unarchive.StatusCode, delete.StatusCode },
                Is.All.EqualTo(HttpStatusCode.NotFound));
            Assert.That(umbra, Is.EqualTo(new[] { new StackOpenCount("Main", false, 1) }));
            Assert.That(acme, Is.EqualTo(new[] { new StackOpenCount("Main", false, 1) }));
        });
    }
}

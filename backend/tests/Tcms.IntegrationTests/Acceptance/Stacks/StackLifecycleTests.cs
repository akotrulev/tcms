using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Stacks;

/// <summary>
/// AC1, AC3, AC4, AC13–AC16 of <c>docs/specs/2026-12-20-stacks-and-open-releases-design.md</c>: adding, naming, renaming, archiving,
/// unarchiving and deleting a stack (TP-011–TP-014, TP-022–TP-033, TP-035, TP-036). Every test starts red on <c>501 not-implemented</c>
/// until B2. Where the spec is silent the contract's operation text is the answer: unarchive of a stack with no release opens
/// <c>1.0.0</c> (OQ3), a name of 0 or 41 characters is <c>400</c> (OQ6).
/// </summary>
[TestFixture]
public sealed class StackLifecycleTests : StacksTest
{
    private static readonly DateTimeOffset LastYear = new(2025, 6, 1, 9, 0, 0, TimeSpan.Zero);

    [Test, Category("AC1"), Category("TP-011")]
    public async Task Should_AddAStackWithItsOpenRelease_When_AManagerAddsBackend()
    {
        var added = await ManagerStacks.CreateAsync(
            World.Project, new CaseBody().With("name", "Backend"), null, HttpStatusCode.Created, Cancellation);

        var listed = await ManagerStacks.ListAsync(World.Project, false, Cancellation);
        var releases = await Api.Releases(World.Manager.Token).ListAsync(World.Project, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(added.Name, Is.EqualTo("Backend"));
            Assert.That(added.ProjectId, Is.EqualTo(World.Project));
            Assert.That(added.Position, Is.EqualTo(1), "Main holds 0 and the new stack goes last");
            Assert.That(added.ArchivedAt, Is.Null);
            Assert.That(added.OpenRelease?.Version, Is.EqualTo("1.0.0"));
            Assert.That(added.OpenRelease?.Status, Is.EqualTo(ReleaseStatus.OPEN));
            Assert.That(listed.Select(stack => stack.Name), Is.EqualTo(new[] { "Main", "Backend" }));
            Assert.That(listed.Single(stack => stack.Name == "Backend").OpenRelease?.Id, Is.EqualTo(added.OpenRelease?.Id));
            Assert.That(releases.Where(release => release.StackName == "Backend").Select(release => release.Version), Is.EqualTo(new[] { "1.0.0" }));
        });
    }

    [Test, Category("AC1"), Category("TP-012")]
    public async Task Should_OpenTheFirstVersionItWasGiven_When_AStackIsAddedWith4Dot2Dot0()
    {
        var added = await ManagerStacks.CreateAsync(
            World.Project, new CaseBody().With("name", "Backend").With("firstVersion", "4.2.0"), null, HttpStatusCode.Created, Cancellation);

        var release = await Api.Releases(World.Manager.Token).GetAsync(added.OpenRelease!.Id, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(added.OpenRelease.Version, Is.EqualTo("4.2.0"));
            Assert.That(release.Version, Is.EqualTo("4.2.0"));
            Assert.That(release.StackName, Is.EqualTo("Backend"));
            Assert.That(release.Status, Is.EqualTo(ReleaseStatus.OPEN));
        });
    }

    [Test, Category("AC1"), Category("TP-013")]
    public async Task Should_AnswerTheFirstStackAndAddNone_When_CreateStackIsReplayedWithOneKey()
    {
        var body = new CaseBody().With("name", "Backend");
        var first = await ManagerStacks.CreateAsync(World.Project, body, "stack-key-1", HttpStatusCode.Created, Cancellation);

        var replay = await ManagerStacks.CreateAsync(World.Project, body, "stack-key-1", HttpStatusCode.OK, Cancellation);

        var counts = await StackRows.OpenReleaseCountsAsync(World.Company, World.Project, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(replay.Id, Is.EqualTo(first.Id));
            Assert.That(counts.Select(count => count.Name), Is.EqualTo(new[] { "Backend", "Main" }));
        });
    }

    [Test, Category("AC4"), Category("TP-014")]
    public async Task Should_StartWithOneActiveMainStack_When_AProjectIsMadeThroughTheApi()
    {
        var admin = await Seed.TrackerMemberAsync(World.Company, "Ada Admin", Cancellation);
        await Seed.CompanyGrantAsync(World.Company, RoleIds.CompanyAdmin, admin, Cancellation);
        var session = await IssuedSessionAsync(admin, World.Company);
        var made = await Api.Projects(session).CreateAsync(
            new ProjectInput(null, null, null, null, "FRS", "Fresh Project"), HttpStatusCode.Created, Cancellation);

        var listed = await Api.Stacks(session).ListAsync(made.Id, false, Cancellation);

        Assert.That(listed, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(listed[0].Name, Is.EqualTo("Main"));
            Assert.That(listed[0].Position, Is.Zero);
            Assert.That(listed[0].ArchivedAt, Is.Null);
            Assert.That(listed[0].OpenRelease?.Version, Is.EqualTo("1.0.0"));
        });
    }

    [Test, Category("AC4"), Category("TP-014")]
    public async Task Should_ListNoReleases_When_TheOnlyStackIsArchived()
    {
        await ManagerStacks.ArchiveAsync(World.Main, HttpStatusCode.OK, Cancellation);

        var releases = await Api.Releases(World.Manager.Token).ListAsync(World.Project, Cancellation);

        Assert.That(releases, Is.Empty, "an empty list is the state of a project with no active stack and no history");
    }

    [Test, Category("AC3"), Category("TP-022")]
    public async Task Should_Answer409NamingTheName_When_AStackDiffersFromAnotherOnlyInCapitals()
    {
        await Flow.StackAsync("Backend");

        var response = await ManagerStacks.CreateRawAsync(World.Project, new CaseBody().With("name", "backend"), null, Cancellation);

        var problem = ApiClient.Deserialize<Problem>(response);
        var counts = await StackRows.OpenReleaseCountsAsync(World.Company, World.Project, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
            Assert.That(problem.Type, Is.EqualTo("stack-name-taken"));
            Assert.That(problem.Detail, Does.Contain("backend"));
            Assert.That(counts.Select(count => count.Name), Is.EqualTo(new[] { "Backend", "Main" }), "no second stack appeared");
        });
    }

    [Test, Category("AC3"), Category("TP-023")]
    public async Task Should_AddOneAndRefuseOne_When_TwoRequestsAddOneNameInDifferentCases()
    {
        var upper = ManagerStacks.CreateRawAsync(World.Project, new CaseBody().With("name", "Mobile"), null, Cancellation);
        var lower = ManagerStacks.CreateRawAsync(World.Project, new CaseBody().With("name", "mobile"), null, Cancellation);

        var answers = await Task.WhenAll(upper, lower);

        var counts = await StackRows.OpenReleaseCountsAsync(World.Company, World.Project, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(answers.Count(answer => answer.StatusCode == HttpStatusCode.Created), Is.EqualTo(1), "one 201");
            Assert.That(answers.Count(answer => answer.StatusCode == HttpStatusCode.Conflict), Is.EqualTo(1), "one 409, never a 500");
            Assert.That(counts.Count(count => string.Equals(count.Name, "mobile", StringComparison.OrdinalIgnoreCase)), Is.EqualTo(1));
        });
    }

    [TestCase(1), TestCase(40)]
    [Category("AC3"), Category("TP-024")]
    public async Task Should_AcceptTheName_When_ItIsBetween1And40Characters(int length)
    {
        var name = new string('n', length);

        var added = await ManagerStacks.CreateAsync(
            World.Project, new CaseBody().With("name", name), null, HttpStatusCode.Created, Cancellation);

        Assert.That(added.Name, Is.EqualTo(name));
    }

    [TestCase("")]
    [TestCase("                                         ")]
    [TestCase("12345678901234567890123456789012345678901")]
    [Category("AC3"), Category("TP-024")]
    public async Task Should_Answer400OnName_When_TheNameIsBlankOr41Characters(string name)
    {
        var response = await ManagerStacks.CreateRawAsync(World.Project, new CaseBody().With("name", name), null, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.ErrorFields(response), Does.Contain("name"));
        });
    }

    [Test, Category("AC3"), Category("TP-024")]
    public async Task Should_AcceptTheSameName_When_AnotherProjectHoldsIt()
    {
        await ManagerStacks.CreateAsync(World.Project, new CaseBody().With("name", "Backend"), null, HttpStatusCode.Created, Cancellation);

        var other = await ManagerStacks.CreateAsync(
            World.OtherProject, new CaseBody().With("name", "Backend"), null, HttpStatusCode.Created, Cancellation);

        Assert.That(other.ProjectId, Is.EqualTo(World.OtherProject));
    }

    [Test, Category("AC13"), Category("TP-025")]
    public async Task Should_ShowTheNewNameOnReleasesIssuesAndRepositories_When_AManagerRenamesAStack()
    {
        var backend = await Flow.StackAsync("Backend", "2.4.0");
        var key = await Flow.TargetingStoryAsync("Pay by card", backend);
        var repository = await Flow.RepositoryAsync("payments-service", backend.Stack);

        var renamed = await ManagerStacks.UpdateAsync(backend.Stack, new CaseBody().With("name", "Server"), HttpStatusCode.OK, Cancellation);

        var releases = await Api.Releases(World.Manager.Token).ListAsync(World.Project, Cancellation);
        var issue = await Api.Issues(World.Manager.Token).GetAsync(key, Cancellation);
        var repositories = await Api.ProjectRepositories(World.Manager.Token).ListAsync(World.Project, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(renamed.Name, Is.EqualTo("Server"));
            Assert.That(renamed.Id, Is.EqualTo(backend.Stack));
            Assert.That(releases.Single(release => release.Id == backend.Release).StackName, Is.EqualTo("Server"));
            Assert.That(issue.Stack?.Name, Is.EqualTo("Server"));
            Assert.That(repositories.Single(row => row.Id == repository).StackId, Is.EqualTo(backend.Stack), "it still names the same stack");
        });
    }

    [Test, Category("AC13"), Category("AC3"), Category("TP-025")]
    public async Task Should_AcceptTheRename_When_OnlyTheCapitalsOfItsOwnNameChange()
    {
        var backend = await Flow.StackAsync("backend");

        var renamed = await ManagerStacks.UpdateAsync(backend.Stack, new CaseBody().With("name", "Backend"), HttpStatusCode.OK, Cancellation);

        Assert.That(renamed.Name, Is.EqualTo("Backend"));
    }

    [Test, Category("AC13"), Category("AC3"), Category("TP-025")]
    public async Task Should_Answer409_When_ARenameTakesAnotherStacksName()
    {
        var backend = await Flow.StackAsync("Backend");
        await Flow.StackAsync("Frontend");

        var response = await ManagerStacks.UpdateRawAsync(backend.Stack, new CaseBody().With("name", "FRONTEND"), Cancellation);

        var problem = ApiClient.Deserialize<Problem>(response);
        var name = await StackRows.StackNameOfAsync(World.Company, backend.Stack, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
            Assert.That(problem.Type, Is.EqualTo("stack-name-taken"));
            Assert.That(name, Is.EqualTo("Backend"));
        });
    }

    [Test, Category("AC14"), Category("TP-026")]
    public async Task Should_ArchiveAndDeleteTheEmptyOpenRelease_When_NothingIsInUse()
    {
        var backend = await Flow.StackAsync("Backend", "2.4.0");
        var closed = await Seed.ClosedReleaseRowAsync(World.Company, World.Project, backend.Stack, "2.3.0", LastYear, LastYear.AddDays(2), Cancellation);
        var key = await Flow.TaggedStoryAsync("Tagged only", backend.Stack);

        var archived = await ManagerStacks.ArchiveAsync(backend.Stack, HttpStatusCode.OK, Cancellation);

        var active = await ManagerStacks.ListAsync(World.Project, false, Cancellation);
        var everything = await ManagerStacks.ListAsync(World.Project, true, Cancellation);
        var counts = await StackRows.OpenReleaseCountsAsync(World.Company, World.Project, Cancellation);
        var readable = await Api.Releases(World.Manager.Token).GetAsync(closed, Cancellation);
        var issue = await Api.Issues(World.Manager.Token).GetAsync(key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(archived.ArchivedAt, Is.Not.Null);
            Assert.That(archived.OpenRelease, Is.Null);
            Assert.That(active.Select(stack => stack.Name), Is.EqualTo(new[] { "Main" }));
            Assert.That(everything.Select(stack => stack.Name), Is.EquivalentTo(new[] { "Main", "Backend" }));
            Assert.That(counts.Single(count => count.Name == "Backend").OpenReleases, Is.Zero);
            Assert.That(readable.Version, Is.EqualTo("2.3.0"), "its old releases stay readable");
            Assert.That(issue.Stack?.Name, Is.EqualTo("Backend"), "issues still tagged with it keep showing it");
        });
    }

    [Test, Category("AC14"), Category("TP-027")]
    public async Task Should_Answer409NamingOneIssue_When_TheOpenReleaseHoldsOne()
    {
        var backend = await Flow.StackAsync("Backend", "2.4.0");
        await Flow.TargetingStoryAsync("First", backend);

        var response = await ManagerStacks.ArchiveRawAsync(backend.Stack, Cancellation);

        var problem = ApiClient.Deserialize<Problem>(response);
        var counts = await StackRows.OpenReleaseCountsAsync(World.Company, World.Project, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
            Assert.That(problem.Type, Is.EqualTo("stack-in-use"));
            Assert.That(problem.Detail, Does.Contain("1 issue"));
            Assert.That(counts.Single(count => count.Name == "Backend"), Is.EqualTo(new StackOpenCount("Backend", false, 1)), "nothing changed");
        });
    }

    [Test, Category("AC14"), Category("TP-027")]
    public async Task Should_Answer409NamingTwoIssues_When_TheOpenReleaseHoldsTargetingAndIncluded()
    {
        var backend = await Flow.StackAsync("Backend", "2.4.0");
        await Flow.TargetingStoryAsync("First", backend);
        await Flow.IncludedStoryAsync("Second", backend);

        var response = await ManagerStacks.ArchiveRawAsync(backend.Stack, Cancellation);

        var problem = ApiClient.Deserialize<Problem>(response);
        var counts = await StackRows.OpenReleaseCountsAsync(World.Company, World.Project, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
            Assert.That(problem.Type, Is.EqualTo("stack-in-use"));
            Assert.That(problem.Detail, Does.Contain("2 issues"));
            Assert.That(counts.Single(count => count.Name == "Backend"), Is.EqualTo(new StackOpenCount("Backend", false, 1)), "nothing changed");
        });
    }

    [Test, Category("AC14"), Category("TP-028")]
    public async Task Should_Answer409NamingTheCutVersion_When_AReleaseOfTheStackIsCut()
    {
        var backend = await Flow.StackAsync("Backend", "2.5.0");
        await Seed.CutReleaseRowAsync(World.Company, World.Project, backend.Stack, "2.4.0", LastYear, Cancellation);

        var response = await ManagerStacks.ArchiveRawAsync(backend.Stack, Cancellation);

        var problem = ApiClient.Deserialize<Problem>(response);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
            Assert.That(problem.Type, Is.EqualTo("stack-in-use"));
            Assert.That(problem.Detail, Does.Contain("2.4.0"));
        });
    }

    [Test, Category("AC14"), Category("TP-029")]
    public async Task Should_ArchiveAndKeepTheStack_When_TheTaggedIssueSitsInNoRelease()
    {
        var backend = await Flow.StackAsync("Backend");
        var key = await Flow.TaggedStoryAsync("Tagged, no release", backend.Stack);

        await ManagerStacks.ArchiveAsync(backend.Stack, HttpStatusCode.OK, Cancellation);

        var placement = await StackRows.PlacementAsync(World.Company, key, Cancellation);
        Assert.That(placement.StackId, Is.EqualTo(backend.Stack));
    }

    [Test, Category("AC14"), Category("TP-029")]
    public async Task Should_ArchiveAndKeepTheStack_When_TheTaggedIssueSitsInAClosedRelease()
    {
        var backend = await Flow.StackAsync("Backend", "2.5.0");
        var closed = await Seed.ClosedReleaseRowAsync(World.Company, World.Project, backend.Stack, "2.4.0", LastYear, LastYear.AddDays(2), Cancellation);
        var key = await Flow.StoryAsync("Shipped");
        await Flow.PlaceAsync(key, backend.Stack, closed, LastYear.AddDays(1));

        await ManagerStacks.ArchiveAsync(backend.Stack, HttpStatusCode.OK, Cancellation);

        var placement = await StackRows.PlacementAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(placement.StackId, Is.EqualTo(backend.Stack));
            Assert.That(placement.ReleaseId, Is.EqualTo(closed));
        });
    }

    [Test, Category("AC14"), Category("TP-026")]
    public async Task Should_AnswerTheStackUnchanged_When_AnArchivedStackIsArchivedAgain()
    {
        var legacy = await Flow.ArchivedStackAsync("Legacy");

        var again = await ManagerStacks.ArchiveAsync(legacy, HttpStatusCode.OK, Cancellation);

        Assert.That(again.OpenRelease, Is.Null);
    }

    [Test, Category("AC15"), Category("AC12"), Category("TP-030")]
    public async Task Should_OpenTheVersionAfterTheLast_When_AStackIsUnarchived()
    {
        var legacy = await Flow.ArchivedStackAsync("Legacy");
        await Seed.ClosedReleaseRowAsync(World.Company, World.Project, legacy, "2.4.0", LastYear, LastYear.AddDays(2), Cancellation);

        var back = await ManagerStacks.UnarchiveAsync(legacy, HttpStatusCode.OK, Cancellation);

        var counts = await StackRows.OpenReleaseCountsAsync(World.Company, World.Project, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(back.ArchivedAt, Is.Null);
            Assert.That(back.OpenRelease?.Version, Is.EqualTo("2.5.0"));
            Assert.That(counts.Single(count => count.Name == "Legacy"), Is.EqualTo(new StackOpenCount("Legacy", false, 1)));
        });
    }

    [Test, Category("AC15"), Category("AC12"), Category("TP-030")]
    public async Task Should_SkipATakenVersion_When_AStackIsUnarchived()
    {
        var legacy = await Flow.ArchivedStackAsync("Legacy");
        await Seed.ClosedReleaseRowAsync(World.Company, World.Project, legacy, "2.4.0", LastYear, LastYear.AddDays(2), Cancellation);
        await Seed.ClosedReleaseRowAsync(World.Company, World.Project, legacy, "2.5.0", LastYear.AddDays(3), LastYear.AddDays(5), Cancellation);

        var back = await ManagerStacks.UnarchiveAsync(legacy, HttpStatusCode.OK, Cancellation);

        Assert.That(back.OpenRelease?.Version, Is.EqualTo("2.6.0"));
    }

    [Test, Category("AC15"), Category("TP-031")]
    public async Task Should_OpenOnePointZeroZero_When_AStackWithNoReleaseIsUnarchived()
    {
        var legacy = await Flow.ArchivedStackAsync("Legacy");

        var back = await ManagerStacks.UnarchiveAsync(legacy, HttpStatusCode.OK, Cancellation);

        Assert.That(back.OpenRelease?.Version, Is.EqualTo("1.0.0"), "OQ3: the contract's 1.0.0 when the stack has no release");
    }

    [Test, Category("AC15"), Category("AC5"), Category("TP-031")]
    public async Task Should_AnswerTheStackUnchangedAndOpenNoSecondRelease_When_AnActiveStackIsUnarchived()
    {
        var response = await ManagerStacks.UnarchiveAsync(World.Main, HttpStatusCode.OK, Cancellation);

        var counts = await StackRows.OpenReleaseCountsAsync(World.Company, World.Project, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.OpenRelease?.Id, Is.EqualTo(World.MainRelease));
            Assert.That(counts.Single(), Is.EqualTo(new StackOpenCount("Main", false, 1)));
        });
    }

    [Test, Category("AC16"), Category("AC22"), Category("TP-032")]
    public async Task Should_DeleteTheStackAndItsEmptyRelease_When_NoIssueEverCarriedIt()
    {
        var backend = await Flow.StackAsync("Backend");
        var repository = await Flow.RepositoryAsync("payments-service", backend.Stack);

        var response = await ManagerStacks.DeleteRawAsync(backend.Stack, Cancellation);

        var counts = await StackRows.OpenReleaseCountsAsync(World.Company, World.Project, Cancellation);
        var releases = await StackRows.ReleaseCountAsync(World.Company, backend.Stack, Cancellation);
        var pointer = await StackRows.RepositoryStackAsync(World.Company, repository, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), response.Content);
            Assert.That(counts.Select(count => count.Name), Is.EqualTo(new[] { "Main" }));
            Assert.That(releases, Is.Zero);
            Assert.That(pointer, Is.Null, "the repository lost its pointer");
        });
    }

    [Test, Category("AC16"), Category("TP-033")]
    public async Task Should_Answer409TellingTheManagerToArchive_When_AnIssueCarriesTheStack()
    {
        var backend = await Flow.StackAsync("Backend");
        await Flow.TaggedStoryAsync("Carries it", backend.Stack);

        var response = await ManagerStacks.DeleteRawAsync(backend.Stack, Cancellation);

        var problem = ApiClient.Deserialize<Problem>(response);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
            Assert.That(problem.Type, Is.EqualTo("stack-has-history"));
            Assert.That(problem.Detail.ToLowerInvariant(), Does.Contain("archive"));
        });
    }

    [Test, Category("AC16"), Category("TP-033")]
    public async Task Should_Answer409_When_ADeletedIssueCarriedTheStack()
    {
        var backend = await Flow.StackAsync("Backend");
        var key = await Flow.TaggedStoryAsync("Carried it once", backend.Stack);
        await Seed.SoftDeleteIssueRowAsync(World.Company, key, Cancellation);

        var response = await ManagerStacks.DeleteRawAsync(backend.Stack, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
            Assert.That(ApiClient.Deserialize<Problem>(response).Type, Is.EqualTo("stack-has-history"));
        });
    }

    [Test, Category("AC16"), Category("TP-033")]
    public async Task Should_Answer409_When_AReleaseOfTheStackIsCut()
    {
        var backend = await Flow.StackAsync("Backend", "2.5.0");
        await Seed.CutReleaseRowAsync(World.Company, World.Project, backend.Stack, "2.4.0", LastYear, Cancellation);

        var response = await ManagerStacks.DeleteRawAsync(backend.Stack, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
            Assert.That(ApiClient.Deserialize<Problem>(response).Type, Is.EqualTo("stack-has-history"));
        });
    }

    [Test, Category("AC16"), Category("TP-033")]
    public async Task Should_Answer409_When_AReleaseOfTheStackIsClosed()
    {
        var backend = await Flow.StackAsync("Backend", "2.5.0");
        await Seed.ClosedReleaseRowAsync(World.Company, World.Project, backend.Stack, "2.4.0", LastYear, LastYear.AddDays(2), Cancellation);

        var response = await ManagerStacks.DeleteRawAsync(backend.Stack, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
            Assert.That(ApiClient.Deserialize<Problem>(response).Type, Is.EqualTo("stack-has-history"));
        });
    }

    [Test, Category("AC1"), Category("AC14"), Category("TP-036")]
    public async Task Should_ListTheStacksInOrderWithTheirLiveIssueCountAndOpenRelease_When_TheProjectHasThree()
    {
        var backend = await Flow.StackAsync("Backend", "2.4.0");
        await Flow.StackAsync("Frontend", "1.1.0");
        await Flow.TaggedStoryAsync("Live one", backend.Stack);
        await Flow.TargetingStoryAsync("Live two", backend);
        var gone = await Flow.TaggedStoryAsync("Deleted", backend.Stack);
        await Seed.SoftDeleteIssueRowAsync(World.Company, gone, Cancellation);

        var listed = await Api.Stacks(World.Member.Token).ListAsync(World.Project, false, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(listed.Select(stack => stack.Name), Is.EqualTo(new[] { "Main", "Backend", "Frontend" }));
            Assert.That(listed.Select(stack => stack.IssueCount), Is.EqualTo(new[] { 0, 2, 0 }));
            Assert.That(listed[1].OpenRelease, Is.EqualTo(new ReleaseRef(backend.Release, ReleaseStatus.OPEN, null, "2.4.0")));
        });
    }

    [Test, Category("AC1"), Category("TP-035")]
    public async Task Should_WriteAnAuditRowAndRaiseStackChanged_When_AStackIsAddedRenamedAndArchived()
    {
        var added = await ManagerStacks.CreateAsync(
            World.Project, new CaseBody().With("name", "Backend"), null, HttpStatusCode.Created, Cancellation);
        var afterAdd = await StackRows.AuditEventsAboutAsync(World.Company, added.Id, Cancellation);
        var eventsAfterAdd = await StackRows.StackChangedEventsAsync(World.Company, Cancellation);

        await ManagerStacks.UpdateAsync(added.Id, new CaseBody().With("name", "Server"), HttpStatusCode.OK, Cancellation);
        var afterRename = await StackRows.AuditEventsAboutAsync(World.Company, added.Id, Cancellation);
        await ManagerStacks.ArchiveAsync(added.Id, HttpStatusCode.OK, Cancellation);
        var afterArchive = await StackRows.AuditEventsAboutAsync(World.Company, added.Id, Cancellation);
        var eventsAfterArchive = await StackRows.StackChangedEventsAsync(World.Company, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(afterAdd, Is.GreaterThan(0), "adding writes an audit row");
            Assert.That(afterRename, Is.GreaterThan(afterAdd), "renaming writes another");
            Assert.That(afterArchive, Is.GreaterThan(afterRename), "archiving writes another");
            Assert.That(eventsAfterAdd, Is.GreaterThan(0), "StackChanged is raised in the company's scope");
            Assert.That(eventsAfterArchive, Is.GreaterThan(eventsAfterAdd));
        });
    }
}

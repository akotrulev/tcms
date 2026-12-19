using System.Net;
using RestSharp;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Tracker;

/// <summary>
/// <c>/issues/{key}/comments</c> and <c>/issues/{key}/watchers</c>: saying something is following it. Ports the Java
/// <c>tracker.CommentEndpointTest</c> (plan 030 Q1).
/// </summary>
/// <remarks>Watchers are read from <c>GET /issues/{key}</c>, not from the write's answer: the two must agree. One case is added: the
/// anonymous <c>401</c>s.</remarks>
[TestFixture]
[Category("BothBackends")]
public sealed class CommentEndpointTests : BothBackendsTest
{
    private Guid leadId;
    private Guid viewerId;
    private string lead = string.Empty;
    private string viewer = string.Empty;
    private string noGrant = string.Empty;
    private Guid company;
    private Guid project;

    [SetUp]
    public async Task SeedTheProject()
    {
        company = await Seed.TrackerCompanyAsync(Cancellation);
        project = await Seed.TrackerProjectAsync(company, "CMNT", "Comment Project", Cancellation);
        leadId = await Seed.TrackerMemberAsync(company, "Leonora Lead", RoleIds.TestLead, [project], Cancellation);
        viewerId = await Seed.TrackerMemberAsync(company, "V. Viewer", RoleIds.Viewer, [project], Cancellation);
        var noGrantId = await Seed.TrackerMemberAsync(company, "N. Grant", Cancellation);
        lead = await IssuedSessionAsync(leadId, company);
        viewer = await IssuedSessionAsync(viewerId, company);
        noGrant = await IssuedSessionAsync(noGrantId, company);
    }

    private IssueFlow Flow => new(Api.Issues(lead), TrackerRows, company, project, Cancellation);

    [Test]
    public async Task Should_MakeTheAuthorAWatcher_When_TheyComment()
    {
        var key = await Flow.FiledAsync("Story", "Expired cards are declined without a message");

        await Api.Issues(viewer).CommentAsync(key, "Filing the expired-card failure under the epic.", Cancellation);

        Assert.That(await Flow.WatcherIdsAsync(key), Does.Contain(viewerId));
    }

    [Test]
    public async Task Should_LetAViewerCommentAndRefuseTheEdit_When_TheyHoldNoIssueEdit()
    {
        var key = await Flow.FiledAsync("Story", "Expired cards are declined without a message");

        var commented = await Api.Issues(viewer).CommentRawAsync(key, "Is this the same as CMNT-1?", Cancellation);
        var edited = await Api.Issues(viewer).UpdateRawAsync(key, new CaseBody().With("title", "Renamed"), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(commented.StatusCode, Is.EqualTo(HttpStatusCode.Created), commented.Content);
            Assert.That(edited.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), edited.Content);
        });
    }

    [Test]
    public async Task Should_StayWatchedOnce_When_WatchingIsSetTwice()
    {
        var key = await Flow.FiledAsync("Story", "Expired cards are declined without a message");

        await Api.Issues(lead).WatchAsync(key, true, Cancellation);
        await Api.Issues(lead).WatchAsync(key, true, Cancellation);

        Assert.That((await Flow.WatcherIdsAsync(key)).Count(id => id == leadId), Is.EqualTo(1));
    }

    [Test]
    public async Task Should_StayUnwatched_When_WatchingIsClearedTwice()
    {
        var key = await Flow.FiledAsync("Story", "Expired cards are declined without a message");
        await Api.Issues(lead).WatchAsync(key, true, Cancellation);

        await Api.Issues(lead).WatchAsync(key, false, Cancellation);
        await Api.Issues(lead).WatchAsync(key, false, Cancellation);

        Assert.That(await Flow.WatcherIdsAsync(key), Does.Not.Contain(leadId));
    }

    [Test]
    public async Task Should_NeitherFailNorRestampTheFollow_When_TheSameAuthorCommentsAgain()
    {
        var key = await Flow.FiledAsync("Story", "Expired cards are declined without a message");

        await Api.Issues(viewer).CommentAsync(key, "First thought.", Cancellation);
        await Api.Issues(viewer).CommentAsync(key, "Second thought.", Cancellation);

        var watchers = await Flow.WatcherIdsAsync(key);
        var thread = await Api.Issues(viewer).CommentsAsync(key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(watchers.Count(id => id == viewerId), Is.EqualTo(1));
            Assert.That(thread.Select(comment => comment.Body), Is.EqualTo(new[] { "First thought.", "Second thought." }));
        });
    }

    [Test]
    public async Task Should_AllowUnfollowingAndKeepTheComment_When_TheAuthorUnfollows()
    {
        var key = await Flow.FiledAsync("Story", "Expired cards are declined without a message");
        await Api.Issues(viewer).CommentAsync(key, "One remark.", Cancellation);

        await Api.Issues(viewer).WatchAsync(key, false, Cancellation);

        var watchers = await Flow.WatcherIdsAsync(key);
        var thread = await Api.Issues(viewer).CommentsAsync(key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(watchers, Does.Not.Contain(viewerId));
            Assert.That(thread, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public async Task Should_AnswerAFieldError_When_TheCommentIsBlank()
    {
        var key = await Flow.FiledAsync("Story", "Expired cards are declined without a message");

        var response = await Api.Issues(viewer).CommentRawAsync(key, "   ", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(response.Content, Does.Contain("Write something first"));
        });
    }

    [Test]
    public async Task Should_Answer404OnEveryRoute_When_TheCallerCannotSeeTheIssue()
    {
        var key = await Flow.FiledAsync("Story", "Expired cards are declined without a message");

        var posted = await Api.Issues(noGrant).CommentRawAsync(key, "Hello", Cancellation);
        var listed = await Api.Issues(noGrant).CommentsRawAsync(key, Cancellation);
        var watched = await Api.Issues(noGrant).WatchRawAsync(key, new CaseBody().With("watching", true), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(posted.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), posted.Content);
            Assert.That(listed.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), listed.Content);
            Assert.That(watched.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), watched.Content);
        });
    }

    [Test]
    public async Task Should_RefuseRatherThanDefaultToUnfollow_When_TheWatchRequestSaysNothing()
    {
        var key = await Flow.FiledAsync("Story", "Expired cards are declined without a message");

        var response = await Api.Issues(lead).WatchRawAsync(key, new CaseBody(), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(response.Content, Does.Contain("whether you want to follow"));
        });
    }

    [Test]
    public async Task Should_CarryTheAuthorsDisplayName_When_ACommentIsWritten()
    {
        var key = await Flow.FiledAsync("Story", "Expired cards are declined without a message");

        var written = await Api.Issues(viewer).CommentAsync(key, "Named, not just attributed to an id.", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(written.Author?.DisplayName, Is.EqualTo("V. Viewer"));
            Assert.That(written.EditedAt, Is.Null);
        });
    }

    [TestCase("GET", "/api/v1/issues/CMNT-1/comments")]
    [TestCase("POST", "/api/v1/issues/CMNT-1/comments")]
    [TestCase("PUT", "/api/v1/issues/CMNT-1/watchers")]
    public async Task Should_Answer401_When_TheCallerIsAnonymous(string method, string path)
    {
        var response = await Api.Operations(string.Empty).SendRawAsync(Enum.Parse<Method>(method, ignoreCase: true), path, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }
}

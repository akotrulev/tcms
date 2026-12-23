using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Board;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.PullRequests;

/// <summary>
/// AC18 and AC20 (the API's part) of <c>docs/specs/2026-12-20-cards-follow-pull-requests-design.md</c>: anyone who can read an issue is served its pull requests, the
/// external text arrives verbatim and within its limits, and <c>branchName</c> is the key and the title as words, cut to 60. The panel, the copy button and the CLI are
/// the UI's and the clients' tests. Red until B3 serves <c>pullRequests</c> and <c>branchName</c> (the stubs serve them empty). Q-5 and Q-9 are planned as stated.
/// </summary>
[TestFixture]
public sealed class IssuePullRequestReadTests : PullRequestTest
{
    [TestCase("Member")]
    [TestCase("MemberAssistant")]
    [TestCase("Ci")]
    [TestCase("Manager")]
    [Category("AC18"), Category("TP-109"), Category("TC-PRS-062")]
    public async Task Should_ServeThePullRequest_When_TheReaderCanReadTheIssue(string who)
    {
        // The CI credential is pinned to Yard, so the issue it can read is one of Yard's.
        var project = who == "Ci" ? World.Yard : await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(project, "acme/solo");
        var key = await Flow.TaskInAsync(project, "To do");
        await Flow.DeliverAsync(hook, hook.Opened(6201, $"{key} a", 1));
        var token = await TokenOfAsync(who);

        var response = await Api.Issues(token).GetRawAsync(key, Cancellation);

        var issue = ApiClient.Deserialize<Issue>(response);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            Assert.That(
                issue.PullRequests.Select(pull => (pull.Repository, pull.Number, pull.Title, pull.State, pull.AuthorLogin, pull.Url)),
                Is.EqualTo(new[] { ("acme/solo", 6201, $"{key} a", PullRequestState.OPEN, "milo-gh", "https://github.com/acme/solo/pull/6201") }));
        });
    }

    [TestCase("NoGrant")]
    [TestCase("Outsider")]
    [Category("AC18"), Category("TP-109"), Category("TC-PRS-062")]
    public async Task Should_Answer404_When_TheReaderHasNoGrantOrBelongsToAnotherCompany(string who)
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");
        var key = await Flow.TaskInAsync(solo, "To do");
        await Flow.DeliverAsync(hook, hook.Opened(6202, $"{key} a", 1));
        var token = await TokenOfAsync(who);

        var response = await Api.Issues(token).GetRawAsync(key, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
    }

    [Test, Category("AC18"), Category("TP-137"), Category("TP-113"), Category("TC-PRS-064")]
    public async Task Should_ServeNewestFirstAndTheHandReportedAddressApart_When_ThreePullRequestsAreLinked()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");
        var key = await Flow.TaskInAsync(solo, "To do");
        await Flow.DeliverAsync(hook, hook.Opened(6401, $"{key} open", 1));
        await Flow.DeliverAsync(hook, hook.MergedInto("release/2", 6402, $"{key} merged", 2));
        await Flow.DeliverAsync(hook, ReferencingWays.Naming(hook, "mention", key, 6403, 3));
        await Api.Issues(World.Member.Token).UpdateAsync(key, new CaseBody().With("prUrl", "https://example.com/pr/7"), Cancellation);

        var issue = await Flow.ReadAsync(key);

        Assert.Multiple(() =>
        {
            Assert.That(issue.PullRequests.Select(pull => pull.Number), Is.EqualTo(new[] { 6403, 6402, 6401 }), "newest updatedAt first");
            Assert.That(
                issue.PullRequests.Select(pull => (pull.Number, pull.Delivers, pull.State, pull.BaseBranch, pull.IntoDefaultBranch)),
                Is.EqualTo(new[]
                {
                    (6403, false, PullRequestState.OPEN, "main", true),
                    (6402, true, PullRequestState.MERGED, "release/2", false),
                    (6401, true, PullRequestState.OPEN, "main", true),
                }));
            Assert.That(issue.PrUrl, Is.EqualTo("https://example.com/pr/7"), "prUrl");
        });
    }

    [Test, Category("AC18"), Category("TP-138"), Category("TC-PRS-064")]
    public async Task Should_KeepOneStableOrder_When_TwoLinksShareOneInstant()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");
        var key = await Flow.TaskInAsync(solo, "To do");
        await Flow.DeliverAsync(hook, hook.Opened(6404, $"{key} one", 4));
        await Flow.DeliverAsync(hook, hook.Opened(6405, $"{key} two", 4));

        var first = await Flow.ReadAsync(key);
        var second = await Flow.ReadAsync(key);

        Assert.Multiple(() =>
        {
            Assert.That(first.PullRequests, Has.Count.EqualTo(2));
            Assert.That(second.PullRequests.Select(pull => pull.Number), Is.EqualTo(first.PullRequests.Select(pull => pull.Number)), "two reads, one order");
        });
    }

    [Test, Category("AC18"), Category("TP-141"), Category("TP-112"), Category("TC-PRS-074")]
    public async Task Should_ServeATitleAndALoginVerbatim_When_TheyLookLikeMarkup()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");
        var key = await Flow.TaskInAsync(solo, "To do");
        await Flow.DeliverAsync(hook, hook.Opened(7401, $"{key} <img src=x onerror=alert(1)>", 1));
        await Flow.DeliverAsync(hook, hook.Opened(7402, $"{key} second", 2) with { Author = "<b>x</b>" });

        var issue = await Flow.ReadAsync(key);

        Assert.Multiple(() =>
        {
            Assert.That(issue.PullRequests.Single(pull => pull.Number == 7401).Title, Is.EqualTo($"{key} <img src=x onerror=alert(1)>"), "title");
            Assert.That(issue.PullRequests.Single(pull => pull.Number == 7402).AuthorLogin, Is.EqualTo("<b>x</b>"), "login");
        });
    }

    [Test, Category("AC18"), Category("TP-141"), Category("TC-PRS-074"), Category("Q-9")]
    public async Task Should_Refuse400AndRecordNothing_When_TheLinkIsAJavascriptAddress()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");
        var key = await Flow.TaskInAsync(solo, "To do");

        var response = await Flow.SendAsync(hook, hook.Opened(7403, $"{key} x", 1) with { Url = "javascript:alert(1)" });

        var queued = await Pulls.QueuedAsync(World.Company, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(queued, Is.Empty, "outbox rows");
        });
    }

    [TestCase(494)]
    [TestCase(495)]
    [Category("AC18"), Category("TP-111"), Category("TC-PRS-097")]
    public async Task Should_StoreTheFirstFiveHundredCharacters_When_TheTitleIsAtOrOverTheLimit(int letters)
    {
        var world = await Parse.BuildAsync();
        var title = $"{world.One} {new string('a', letters)}";

        await Flow.DeliverAsync(world.Hook, world.Hook.Opened(9701, title, 1));

        var link = (await Flow.LinksAsync(world.One)).Single();
        Assert.That(link.Title, Is.EqualTo($"{world.One} {new string('a', 494)}"), "the stored title is the first 500 characters");
    }

    [TestCase(2000, HttpStatusCode.Accepted)]
    [TestCase(2001, HttpStatusCode.BadRequest)]
    [Category("AC18"), Category("TP-111"), Category("TC-PRS-097"), Category("OQ15")]
    public async Task Should_AnswerTheStatusOfW9_When_TheLinkIsThisManyCharacters(int length, HttpStatusCode expected)
    {
        var world = await Parse.BuildAsync();
        var prefix = "https://github.com/acme/parse/pull/";
        var url = prefix + new string('x', length - prefix.Length);

        var response = await Flow.SendAsync(world.Hook, world.Hook.Opened(9702, $"{world.One} x", 1) with { Url = url });

        Assert.That(response.StatusCode, Is.EqualTo(expected), response.Content);
    }

    [TestCase("Fix login redirect", "prs-1-fix-login-redirect")]
    [TestCase("  Spaced   out  --  title  ", "prs-1-spaced-out-title")]
    [TestCase("Café Ünï crash ✓ fix", "prs-1-caf-n-crash-fix")]
    [TestCase("Ünïcode", "prs-1-n-code")]
    [TestCase("!!! ???", "prs-1")]
    [TestCase("Follow up PRS-2 on login", "prs-1-follow-up-prs-2-on-login")]
    [TestCase("Fix the login redirect after a session timeout on mobile Safari ok", "prs-1-fix-the-login-redirect-after-a-session-timeout-on-mobi")]
    [TestCase(
        "abcdefgh abcdefgh abcdefgh abcdefgh abcdefgh abcdefgh",
        "prs-1-abcdefgh-abcdefgh-abcdefgh-abcdefgh-abcdefgh-abcdefgh")]
    [TestCase(
        "abcdefgh abcdefgh abcdefgh abcdefgh abcdefgh abcdefghi",
        "prs-1-abcdefgh-abcdefgh-abcdefgh-abcdefgh-abcdefgh-abcdefghi")]
    [TestCase(
        "abcdefgh abcdefgh abcdefgh abcdefgh abcdefgh abcdefghij",
        "prs-1-abcdefgh-abcdefgh-abcdefgh-abcdefgh-abcdefgh-abcdefghi")]
    [TestCase(
        "abcdefgh abcdefgh abcdefgh abcdefgh abcdefgh abcdefgh x",
        "prs-1-abcdefgh-abcdefgh-abcdefgh-abcdefgh-abcdefgh-abcdefgh")]
    [Category("AC20"), Category("TP-041"), Category("TP-042"), Category("TP-120"), Category("TC-PRS-024"), Category("TC-PRS-025"), Category("TC-PRS-071"), Category("Q-4")]
    public async Task Should_ServeTheKeyAndTheTitleAsWordsCutToSixty_When_TheTitleIsRead(string title, string expected)
    {
        var world = await Parse.BuildAsync();
        await Api.Issues(World.Member.Token).UpdateAsync(world.One, new CaseBody().With("title", title), Cancellation);

        var issue = await Flow.ReadAsync(world.One);

        Assert.That(issue.BranchName, Is.EqualTo(expected), $"title '{title}'");
    }

    [Test, Category("AC20"), Category("TP-042"), Category("TC-PRS-099")]
    public async Task Should_FollowATitleEditOnTheNextRead_When_TheTitleChanges()
    {
        var world = await Parse.BuildAsync();
        var issues = Api.Issues(World.Member.Token);
        await issues.UpdateAsync(world.One, new CaseBody().With("title", "Fix login redirect"), Cancellation);
        var first = await Flow.ReadAsync(world.One);

        await issues.UpdateAsync(world.One, new CaseBody().With("title", "Fix logout redirect"), Cancellation);

        var second = await Flow.ReadAsync(world.One);
        Assert.Multiple(() =>
        {
            Assert.That(first.BranchName, Is.EqualTo("prs-1-fix-login-redirect"), "before the edit");
            Assert.That(second.BranchName, Is.EqualTo("prs-1-fix-logout-redirect"), "after the edit");
        });
    }

    [Test, Category("AC20"), Category("AC4"), Category("TP-043"), Category("TC-PRS-026"), Category("Q-5")]
    public async Task Should_MoveBothIssues_When_ABranchBuiltFromTheServedNameAlsoNamesAnotherKey()
    {
        var world = await Parse.BuildAsync();
        await Api.Issues(World.Member.Token).UpdateAsync(world.One, new CaseBody().With("title", "Follow up PRS-2 on login"), Cancellation);
        var branch = (await Flow.ReadAsync(world.One)).BranchName;

        await Flow.DeliverAsync(world.Hook, world.Hook.Opened(2601, "x", 1) with { Head = branch });

        var one = await Flow.MarksAsync(world.One);
        var two = await Flow.MarksAsync(world.Two);
        Assert.Multiple(() =>
        {
            Assert.That(branch, Is.EqualTo("prs-1-follow-up-prs-2-on-login"), "branchName");
            Assert.That(one.StatusName, Is.EqualTo("In review"), "the issue the branch is named for");
            Assert.That(two.StatusName, Is.EqualTo("In review"), "the other key the branch names");
        });
    }
}

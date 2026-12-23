using System.Diagnostics;
using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Board;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.PullRequests;

/// <summary>
/// AC3 and AC21 of <c>docs/specs/2026-12-20-cards-follow-pull-requests-design.md</c>: the anonymous delivery route answers by its signature alone, refuses what is
/// not signed, and never lets one repository's delivery reach another project's or company's issue (TD1 §10.2). Red on <c>501</c> until B2 serves
/// <c>receiveGithubDelivery</c>; the isolation tests also need B3 to move a card. Q-13 (the order of refusals) and Q-14 (an ignored delivery stamps
/// <c>last_delivery_at</c>) are planned as stated.
/// </summary>
/// <remarks>
/// A database of its own: one test takes the outbox pass over every company, which on the run's database delivers every
/// other fixture's waiting messages and costs a visit to each of the thousands of companies the run seeds.
/// </remarks>
[TestFixture]
[OwnDatabase]
public sealed class DeliverySignatureTests : PullRequestTest
{
    [TestCase("a random GUID")]
    [TestCase("not a GUID")]
    [Category("AC3"), Category("TP-011"), Category("TC-PRS-012")]
    public async Task Should_Answer404AndStampNothing_When_TheAddressIsUnknown(string kind)
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");

        var response = await Flow.Deliveries.PostRawAsync(
            UnknownHooks.Path(kind), "pull_request", "{ not json", null, "application/json", Cancellation);

        var stored = await Pulls.ConnectionAsync(World.Company, hook.RepositoryId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
            Assert.That(stored!.LastRefusedAt, Is.Null, "last_refused_at");
            Assert.That(stored.LastDeliveryAt, Is.Null, "last_delivery_at");
        });
    }

    [Test, Category("AC3"), Category("TP-012"), Category("TC-PRS-002")]
    public async Task Should_Answer401WithNoBodyAndStampTheRefusal_When_TheSignatureIsMissing()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");
        var key = await Flow.TaskInAsync(solo, "To do");

        var response = await Flow.SendRawAsync(hook, "pull_request", hook.Opened(1, $"{key} a", 1).ToJson(), null, "application/json");

        var stored = await Pulls.ConnectionAsync(World.Company, hook.RepositoryId, Cancellation);
        var queued = await Pulls.QueuedAsync(World.Company, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), response.Content);
            Assert.That(response.Content, Is.Null.Or.Empty, "the body");
            Assert.That(stored!.LastRefusedAt, Is.EqualTo(TargetNow), "last_refused_at");
            Assert.That(stored.LastDeliveryAt, Is.Null, "last_delivery_at");
            Assert.That(queued, Is.Empty, "outbox rows");
        });
    }

    [TestCase("another secret")]
    [TestCase("altered body")]
    [TestCase("no prefix")]
    [TestCase("legacy sha1 only")]
    [TestCase("non-hex")]
    [TestCase("too short")]
    [TestCase("too long")]
    [TestCase("upper case")]
    [TestCase("not json, wrongly signed")]
    [Category("AC3"), Category("TP-013"), Category("TP-116"), Category("TP-117"), Category("TC-PRS-093"), Category("OQ22")]
    public async Task Should_Answer401AndChangeNothing_When_TheSignatureIsDefective(string defect)
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");
        var key = await Flow.TaskInAsync(solo, "To do");
        var delivery = SignatureDefects.Of(defect, hook.Secret, hook.Opened(1, $"{key} a", 1).ToJson());

        var response = await Flow.SendRawAsync(hook, "pull_request", delivery.Body, delivery.Signature, "application/json", delivery.Headers);

        await Flow.DrainAsync(hook);
        var stored = await Pulls.ConnectionAsync(World.Company, hook.RepositoryId, Cancellation);
        var marks = await Flow.MarksAsync(key);
        var queued = await Pulls.QueuedAsync(World.Company, Cancellation);
        var links = await Flow.LinksAsync(key);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), response.Content);
            Assert.That(response.Content, Is.Null.Or.Empty, "the body");
            Assert.That(stored!.LastRefusedAt, Is.EqualTo(TargetNow), "last_refused_at");
            Assert.That(queued, Is.Empty, "outbox rows");
            Assert.That(links, Is.Empty, "links");
            Assert.That(marks.StatusName, Is.EqualTo("To do"), "status");
        });
    }

    [Test, Category("AC1"), Category("AC3"), Category("TP-014"), Category("TC-PRS-002")]
    public async Task Should_StampOnlyTheRefusal_When_AWrongSignatureFollowsAGoodPing()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");
        await Flow.PingAsync(hook);
        var afterPing = await Pulls.ConnectionAsync(World.Company, hook.RepositoryId, Cancellation);
        var wrong = SignatureDefects.Of("another secret", hook.Secret, "{}");

        var response = await Flow.SendRawAsync(hook, "ping", wrong.Body, wrong.Signature, "application/json");

        var afterRefusal = await Pulls.ConnectionAsync(World.Company, hook.RepositoryId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), response.Content);
            Assert.That(afterPing!.LastRefusedAt, Is.Null, "refused before");
            Assert.That(afterRefusal!.LastRefusedAt, Is.EqualTo(TargetNow), "last_refused_at");
            Assert.That(afterRefusal.LastDeliveryAt, Is.EqualTo(afterPing.LastDeliveryAt), "last_delivery_at");
        });
    }

    [Test, Category("AC3"), Category("TP-015"), Category("TC-PRS-003")]
    public async Task Should_Refuse401TheOldSecretAndAcceptTheNew_When_TheSecretWasRotated()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var old = await Flow.ConnectAsync(solo, "acme/solo");
        var fresh = await Flow.RotateAsync(old);

        var withOld = await Flow.PingAsync(old);
        var withNew = await Flow.PingAsync(fresh);

        Assert.Multiple(() =>
        {
            Assert.That(withOld.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), "the old secret");
            Assert.That(withNew.StatusCode, Is.EqualTo(HttpStatusCode.OK), "the new secret");
            Assert.That(fresh.Path, Is.EqualTo(old.Path), "the address");
        });
    }

    [Test, Category("AC3"), Category("TP-016"), Category("TC-PRS-003")]
    public async Task Should_Answer404TheOldAddressForever_When_TheRepositoryIsDisconnectedAndConnectedAgain()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var old = await Flow.ConnectAsync(solo, "acme/solo");
        await Flow.Connections(World.Manager.Token).DisconnectRawAsync(solo.Id, old.RepositoryId, Cancellation);

        var afterDisconnect = await Flow.PingAsync(old);
        var again = await Flow.ConnectRepositoryAsync(World.Company, World.Manager.Token, solo.Id, old.RepositoryId, "acme/solo");
        var afterReconnect = await Flow.PingAsync(old);
        var onTheNewAddress = await Flow.PingAsync(again);

        Assert.Multiple(() =>
        {
            Assert.That(afterDisconnect.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "signed, to the old address, disconnected");
            Assert.That(again.Path, Is.Not.EqualTo(old.Path), "a new address");
            Assert.That(afterReconnect.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "signed, to the old address, reconnected");
            Assert.That(onTheNewAddress.StatusCode, Is.EqualTo(HttpStatusCode.OK), "the new address");
        });
    }

    [Test, Category("AC3"), Category("AC18"), Category("TP-009"), Category("TC-PRS-082")]
    public async Task Should_Answer404AndKeepTheLinks_When_TheRepositoryIsDeleted()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");
        var key = await Flow.TaskInAsync(solo, "To do");
        await Flow.DeliverAsync(hook, hook.Opened(1, $"{key} a", 1));

        var deleted = await Api.ProjectRepositories(World.Manager.Token).DeleteRawAsync(solo.Id, hook.RepositoryId, Cancellation);
        var ping = await Flow.PingAsync(hook);

        var connection = await Pulls.ConnectionAsync(World.Company, hook.RepositoryId, Cancellation);
        var lookup = await Pulls.LookupAsync(World.Company, hook.ConnectionId, Cancellation);
        var links = await Flow.LinksAsync(key);
        Assert.Multiple(() =>
        {
            Assert.That((int)deleted.StatusCode, Is.InRange(200, 299), deleted.Content);
            Assert.That(ping.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "the old address");
            Assert.That(connection, Is.Null, "github_connection row");
            Assert.That(lookup, Is.Null, "github_hook_lookup row");
            Assert.That(links.Select(link => link.State), Is.EqualTo(new[] { "OPEN" }), "the link stays");
        });
    }

    [TestCase("opened", false, false, "OPEN")]
    [TestCase("reopened", false, false, "OPEN")]
    [TestCase("edited", false, false, "OPEN")]
    [TestCase("ready_for_review", false, false, "OPEN")]
    [TestCase("converted_to_draft", true, false, "DRAFT")]
    [TestCase("closed", false, false, "CLOSED")]
    [Category("AC3"), Category("AC4"), Category("TP-017"), Category("TC-PRS-013")]
    public async Task Should_QueueOneEventWithThePostedLiterals_When_AnAcceptedActionArrives(string action, bool draft, bool merged, string expectedState)
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");
        var key = await Flow.TaskInAsync(solo, "To do");
        var payload = new PullRequestPayload(action, 1301, "acme/solo", Stamp.At(7))
        {
            Title = $"{key} x",
            Head = "work-1301",
            Draft = draft,
            Merged = merged,
            Description = "the description text no event may carry",
        };

        var response = await Flow.SendAsync(hook, payload);

        var queued = await Pulls.QueuedAsync(World.Company, Cancellation);
        Assert.That(queued, Has.Count.EqualTo(1), "outbox rows");
        var delivered = QueuedPullRequestEvent.Read(queued[0]);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Accepted), response.Content);
            Assert.That(delivered.Repository, Is.EqualTo("acme/solo"));
            Assert.That(delivered.Number, Is.EqualTo(1301));
            Assert.That(delivered.Url, Is.EqualTo("https://github.com/acme/solo/pull/1301"));
            Assert.That(delivered.Title, Is.EqualTo($"{key} x"));
            Assert.That(delivered.BaseBranch, Is.EqualTo("main"));
            Assert.That(delivered.IntoDefaultBranch, Is.True, "intoDefaultBranch");
            Assert.That(delivered.FromFork, Is.False, "fromFork");
            Assert.That(delivered.AuthorLogin, Is.EqualTo("milo-gh"));
            Assert.That(delivered.State, Is.EqualTo(expectedState));
            Assert.That(delivered.UpdatedAt, Is.EqualTo(Stamp.At(7)));
            Assert.That(delivered.References.Select(reference => (reference.IssueKey, reference.Delivers)), Is.EqualTo(new[] { (key, true) }));
            Assert.That(queued[0].Payload, Does.Not.Contain("the description text no event may carry"), "the description is not stored");
        });
    }

    [Test, Category("AC1"), Category("TP-017"), Category("TC-PRS-013")]
    public async Task Should_Answer200AndQueueNothing_When_APingIsSigned()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");

        var response = await Flow.PingAsync(hook);

        var queued = await Pulls.QueuedAsync(World.Company, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            Assert.That(queued, Is.Empty, "outbox rows");
        });
    }

    [TestCase("push", "{}")]
    [TestCase("issues", "{}")]
    [TestCase("pull_request_review", "{}")]
    [Category("AC3"), Category("TP-021"), Category("TC-PRS-014"), Category("Q-14")]
    public async Task Should_Answer202AndQueueNothing_When_AnotherEventArrives(string eventName, string body)
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");

        var response = await Flow.SendEventAsync(hook, eventName, body);

        var stored = await Pulls.ConnectionAsync(World.Company, hook.RepositoryId, Cancellation);
        var queued = await Pulls.QueuedAsync(World.Company, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Accepted), response.Content);
            Assert.That(queued, Is.Empty, "outbox rows");
            Assert.That(stored!.LastDeliveryAt, Is.EqualTo(TargetNow), "last_delivery_at");
        });
    }

    [TestCase("labeled")]
    [TestCase("synchronize")]
    [TestCase("assigned")]
    [TestCase("review_requested")]
    [TestCase("locked")]
    [Category("AC3"), Category("AC11"), Category("TP-021"), Category("TP-082"), Category("TC-PRS-014"), Category("Q-14")]
    public async Task Should_Answer202AndQueueNothing_When_AnIgnoredActionArrives(string action)
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");
        var payload = new PullRequestPayload(action, 1401, "acme/solo", Stamp.At(5)) { Title = "Change" };

        var response = await Flow.SendAsync(hook, payload);

        var queued = await Pulls.QueuedAsync(World.Company, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Accepted), response.Content);
            Assert.That(queued, Is.Empty, "outbox rows");
        });
    }

    [Test, Category("AC3"), Category("TP-021"), Category("TP-160"), Category("TC-PRS-014"), Category("Q-14")]
    public async Task Should_Answer202AndQueueNothing_When_TheProjectIsArchived()
    {
        var old = await Stage.ProjectAsync("OLD", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(old, "acme/old");
        var key = await Flow.TaskInAsync(old, "To do");
        await Seed.ProjectArchivedRowAsync(World.Company, old.Id, Cancellation);

        var response = await Flow.SendAsync(hook, hook.Opened(1, $"{key} a", 1));

        var stored = await Pulls.ConnectionAsync(World.Company, hook.RepositoryId, Cancellation);
        var queued = await Pulls.QueuedAsync(World.Company, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Accepted), response.Content);
            Assert.That(queued, Is.Empty, "outbox rows");
            Assert.That(stored!.LastDeliveryAt, Is.Null, "last_delivery_at");
        });
    }

    [Test, Category("AC3"), Category("TP-025"), Category("TC-PRS-014")]
    public async Task Should_JudgeTheSignatureAlone_When_TheRequestCarriesAGarbageBearerToken()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");
        var body = """{"zen":"x","repository":{"full_name":"acme/solo"}}""";

        var signed = await Flow.SendRawAsync(hook, "ping", body, DeliverySignature.Of(hook.Secret, body), "application/json", ("Authorization", "Bearer x"));
        var unsigned = await Flow.SendRawAsync(hook, "ping", body, null, "application/json", ("Authorization", "Bearer x"));

        Assert.Multiple(() =>
        {
            Assert.That(signed.StatusCode, Is.EqualTo(HttpStatusCode.OK), "signed");
            Assert.That(unsigned.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), "unsigned");
        });
    }

    [TestCase("application/json", HttpStatusCode.Accepted)]
    [TestCase("application/json; charset=utf-8", HttpStatusCode.Accepted)]
    [TestCase("application/x-www-form-urlencoded", HttpStatusCode.UnsupportedMediaType)]
    [TestCase(null, HttpStatusCode.UnsupportedMediaType)]
    [Category("AC1"), Category("TP-019"), Category("TC-PRS-094")]
    public async Task Should_AnswerTheStatusOfTheContentType_When_ASignedBodyArrives(string? contentType, HttpStatusCode expected)
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");
        var body = hook.Opened(1, "Change", 1).ToJson();

        var response = await Flow.SendRawAsync(hook, "pull_request", body, DeliverySignature.Of(hook.Secret, body), contentType);

        Assert.That(response.StatusCode, Is.EqualTo(expected), response.Content);
    }

    [TestCase(5_242_879, HttpStatusCode.Accepted)]
    [TestCase(5_242_880, HttpStatusCode.Accepted)]
    [TestCase(5_242_881, HttpStatusCode.RequestEntityTooLarge)]
    [Category("AC3"), Category("TP-018"), Category("TC-PRS-095")]
    public async Task Should_AnswerTheStatusOfW8_When_TheBodyIsThisManyBytes(int totalBytes, HttpStatusCode expected)
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");
        var payload = hook.Opened(1, "Change", 1).PaddedTo(totalBytes);

        var response = await Flow.SendAsync(hook, payload);

        Assert.That(response.StatusCode, Is.EqualTo(expected), "size " + totalBytes);
    }

    [Test, Category("AC3"), Category("TP-018"), Category("TC-PRS-095")]
    public async Task Should_RecordNothing_When_TheBodyIsOverTheCap()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");

        await Flow.SendAsync(hook, hook.Opened(1, "Change", 1).PaddedTo(5_242_881));

        Assert.That(await Pulls.QueuedAsync(World.Company, Cancellation), Is.Empty, "outbox rows");
    }

    [TestCase("action")]
    [TestCase("number")]
    [TestCase("pull_request.html_url")]
    [TestCase("pull_request.title")]
    [TestCase("pull_request.base.ref")]
    [TestCase("pull_request.base.repo")]
    [TestCase("pull_request.head.ref")]
    [TestCase("pull_request.user.login")]
    [TestCase("pull_request.draft")]
    [TestCase("pull_request.merged")]
    [TestCase("pull_request.updated_at")]
    [TestCase("repository.full_name")]
    [Category("AC3"), Category("TP-020"), Category("TC-PRS-096")]
    public async Task Should_Answer400AndRecordNothing_When_ASignedPullRequestLacksAFieldTheReceiverReads(string missing)
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");

        var response = await Flow.SendAsync(hook, hook.Opened(1, "Change", 1).Without(missing));

        var queued = await Pulls.QueuedAsync(World.Company, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(queued, Is.Empty, "outbox rows");
        });
    }

    [TestCase("this is not json")]
    [TestCase("[1,2,3]")]
    [Category("AC3"), Category("TP-020"), Category("TC-PRS-096")]
    public async Task Should_Answer400AndRecordNothing_When_ASignedBodyIsNotAPullRequestObject(string body)
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");

        var response = await Flow.SendEventAsync(hook, "pull_request", body);

        var queued = await Pulls.QueuedAsync(World.Company, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(queued, Is.Empty, "outbox rows");
        });
    }

    [Test, Category("AC3"), Category("TP-020"), Category("TC-PRS-096")]
    public async Task Should_Accept202_When_TheDescriptionIsNull()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");

        var response = await Flow.SendAsync(hook, hook.Opened(1, "Change", 1) with { Description = null });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Accepted), response.Content);
    }

    [Test, Category("AC3"), Category("AC19"), Category("TP-020"), Category("TP-023"), Category("TC-PRS-096"), Category("OQ9")]
    public async Task Should_Accept202AndListItFromAFork_When_TheHeadRepositoryWasDeleted()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");
        var key = await Flow.TaskInAsync(solo, "To do");

        var response = await Flow.SendAsync(hook, hook.Opened(1, $"{key} a", 1) with { HeadRepositoryDeleted = true });
        await Flow.DrainAsync(hook);

        var links = await Flow.LinksAsync(key);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Accepted), response.Content);
            Assert.That(links.Select(link => link.FromFork), Is.EqualTo(new[] { true }), "from_fork");
        });
    }

    [Test, Category("AC21"), Category("TP-026"), Category("TC-PRS-084")]
    public async Task Should_MoveOnlyTheIssueOfTheSameCompany_When_TwoCompaniesHoldTheSameProjectKey()
    {
        var twin = await UmbraTwinAsync();
        var acme = await Flow.ConnectAsync(World.Yard, "acme/yard-api");
        var umbra = await Flow.ConnectAsync(World.UmbraCompany, twin.ManagerToken, twin.Project.Id, "umbra/yard-api");
        var acmeKey = await Stage.CardAsync(World.Yard, IssueStatusRole.TO_DO, "Acme card", World.Yard.Backend, Placement.Tagged);

        var acmeSent = await Flow.QueueAsync(acme, acme.Opened(8401, $"{acmeKey} a", 1));
        var umbraSent = await Flow.QueueAsync(umbra, umbra.Opened(8402, $"{twin.IssueKey} b", 1));
        var crossed = await Flow.PingAsync(acme with { Secret = umbra.Secret });
        await OutboxDrain.EveryCompanyAsync(Cancellation);

        var acmeLinks = await Flow.LinksAsync(acmeKey);
        var umbraLinks = await Pulls.LinksAsync(World.UmbraCompany, twin.IssueKey, Cancellation);
        var acmeMarks = await Flow.MarksAsync(acmeKey);
        var umbraMarks = await BoardRows.MarksAsync(World.UmbraCompany, twin.IssueKey, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(acmeKey, Is.EqualTo(twin.IssueKey), "the twin keys are the same");
            Assert.That(acmeSent.StatusCode, Is.EqualTo(HttpStatusCode.Accepted));
            Assert.That(umbraSent.StatusCode, Is.EqualTo(HttpStatusCode.Accepted));
            Assert.That(crossed.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), "Umbra's secret on Acme's address");
            Assert.That(acmeLinks.Select(link => link.Number), Is.EqualTo(new[] { 8401 }), "Acme's issue");
            Assert.That(umbraLinks.Select(link => link.Number), Is.EqualTo(new[] { 8402 }), "Umbra's issue");
            Assert.That(acmeMarks.StatusName, Is.EqualTo("In review"), "Acme's status");
            Assert.That(umbraMarks.StatusName, Is.EqualTo("In review"), "Umbra's status");
        });
    }

    [Test, Category("AC21"), Category("AC8"), Category("TP-027"), Category("TC-PRS-085")]
    public async Task Should_MoveOnlyTheIssueOfTheConnectedProject_When_ADeliveryAlsoNamesAnotherProjectsKey()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(World.Yard, "acme/yard-api");
        var yardKey = await Flow.TaskInAsync(World.Yard, "To do");
        var soloKey = await Flow.TaskInAsync(solo, "To do");

        await Flow.DeliverAsync(hook, hook.Opened(8501, $"{yardKey} and {soloKey}", 1));

        var yardMarks = await Flow.MarksAsync(yardKey);
        var soloMarks = await Flow.MarksAsync(soloKey);
        var soloIssue = await Flow.ReadAsync(soloKey);
        Assert.Multiple(() =>
        {
            Assert.That(yardMarks.StatusName, Is.EqualTo("In review"), "the connected project's issue");
            Assert.That(soloMarks.StatusName, Is.EqualTo("To do"), "the other project's issue");
            Assert.That(soloIssue.PullRequests, Is.Empty, "the other project's issue lists nothing");
        });
    }

    [Test, Category("AC21"), Category("TP-028"), Category("TC-PRS-085")]
    public async Task Should_KeepTwoProjectsApart_When_TheyShareARepositoryName()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var yardHook = await Flow.ConnectAsync(World.Yard, "acme/shared");
        var soloHook = await Flow.ConnectAsync(solo, "acme/shared");
        var yardKey = await Flow.TaskInAsync(World.Yard, "To do");
        var soloKey = await Flow.TaskInAsync(solo, "To do");
        var title = $"{yardKey} {soloKey}";

        await Flow.DeliverAsync(yardHook, yardHook.Opened(8502, title, 1));
        var soloAfterYard = await Flow.MarksAsync(soloKey);
        await Flow.DeliverAsync(soloHook, soloHook.Opened(8502, title, 1));

        var yardMarks = await Flow.MarksAsync(yardKey);
        var soloMarks = await Flow.MarksAsync(soloKey);
        var yardLinks = await Flow.LinksAsync(yardKey);
        var soloLinks = await Flow.LinksAsync(soloKey);
        Assert.Multiple(() =>
        {
            Assert.That(soloAfterYard.StatusName, Is.EqualTo("To do"), "Solo's issue after the delivery through Yard's address");
            Assert.That(yardMarks.StatusName, Is.EqualTo("In review"), "Yard's issue");
            Assert.That(soloMarks.StatusName, Is.EqualTo("In review"), "Solo's issue");
            Assert.That(yardLinks, Has.Count.EqualTo(1), "Yard's issue lists its own link once");
            Assert.That(soloLinks, Has.Count.EqualTo(1), "Solo's issue lists its own link once");
        });
    }

    [Test, Category("AC21"), Category("TP-029"), Category("TC-PRS-084")]
    public async Task Should_ShowAnotherCompanyNothing_When_ItReadsTheConnectionsOrTheIssueOfAcme()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");
        var soloKey = await Flow.TaskInAsync(solo, "To do");
        await Flow.DeliverAsync(hook, hook.Opened(1, $"{soloKey} a", 1));

        var connections = await Flow.Connections(World.Outsider.Token).ListRawAsync(solo.Id, Cancellation);
        var issue = await Api.Issues(World.Outsider.Token).GetRawAsync(soloKey, Cancellation);

        var lookupColumns = await Pulls.LookupColumnsAsync(World.Company, Cancellation);
        var lookedUp = await Pulls.LookupAsync(World.Company, hook.ConnectionId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(connections.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "the connection list");
            Assert.That(issue.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "the issue");
            Assert.That(lookupColumns, Is.EqualTo(new[] { "company_id", "hook_id" }), "github_hook_lookup holds only these");
            Assert.That(lookedUp, Is.EqualTo(World.Company), "the lookup names the company");
        });
    }

    [Test, Category("AC3"), Category("TP-157"), Category("TC-PRS-090"), Category("OQ17")]
    public async Task Should_PutNoSecretHookIdBranchTitleOrLoginOnASpan_When_DeliveriesAreReceived()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");
        var key = await Flow.TaskInAsync(solo, "To do");
        var spans = new List<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = _ => true,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity =>
            {
                lock (spans)
                {
                    spans.Add(activity);
                }
            },
        };
        ActivitySource.AddActivityListener(listener);
        var leaky = hook.Opened(1, $"{key} leakcheck-title-7f3a", 1) with { Head = "leakcheck-branch-7f3a", Author = "leakcheck-login-7f3a" };

        await Flow.DeliverAsync(hook, leaky);
        await Flow.SendRawAsync(hook, "pull_request", leaky.ToJson(), SignatureDefects.Of("another secret", hook.Secret, "{}").Signature, "application/json");

        Activity[] seen;
        lock (spans)
        {
            seen = [.. spans];
        }

        var values = seen.SelectMany(span => span.TagObjects.Select(tag => tag.Value?.ToString() ?? string.Empty)).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(seen.Select(span => span.OperationName), Does.Contain("integration.github_delivery"), "the delivery span");
            Assert.That(values, Has.None.Contain(hook.Secret), "secret");
            Assert.That(values, Has.None.Contain(hook.ConnectionId.ToString("D")), "hook id");
            Assert.That(values, Has.None.Contain("leakcheck-title-7f3a"), "title");
            Assert.That(values, Has.None.Contain("leakcheck-branch-7f3a"), "branch");
            Assert.That(values, Has.None.Contain("leakcheck-login-7f3a"), "login");
        });
    }
}

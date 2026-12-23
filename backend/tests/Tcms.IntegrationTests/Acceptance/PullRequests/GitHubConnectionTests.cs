using System.Net;
using System.Text;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Board;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.PullRequests;

/// <summary>
/// AC1 and AC2 of <c>docs/specs/2026-12-20-cards-follow-pull-requests-design.md</c>: a Manager connects a repository, is shown the address and the secret once,
/// and nobody else connects, rotates or disconnects (TD1 §10.1). Red on <c>501</c> until B2 serves <c>connectGithub</c>, <c>listGithubConnections</c> and
/// <c>disconnectGithub</c>. Q-1 (the list is Manager-only) is planned as stated.
/// </summary>
[TestFixture]
public sealed class GitHubConnectionTests : PullRequestTest
{
    [Test, Category("AC1"), Category("TP-001"), Category("TC-PRS-011")]
    public async Task Should_Answer201WithTheAddressAndAThirtyTwoByteSecret_When_TheManagerConnectsARepository()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var repository = await Seed.RepositoryRowAsync(World.Company, solo.Id, "acme-solo", null, Cancellation);

        var shown = await Flow.Connections(World.Manager.Token).ConnectAsync(solo.Id, repository, HttpStatusCode.Created, Cancellation);

        var stored = await Pulls.ConnectionAsync(World.Company, repository, Cancellation);
        Assert.That(stored, Is.Not.Null, "github_connection row");
        Assert.Multiple(() =>
        {
            Assert.That(shown.Connection.HookUrl, Is.EqualTo($"http://localhost:5173/api/v1/hooks/github/{stored!.Id:D}"));
            Assert.That(shown.Connection.RepositoryId, Is.EqualTo(repository));
            Assert.That(shown.Connection.LastDeliveryAt, Is.Null, "lastDeliveryAt");
            Assert.That(shown.Connection.LastRefusedAt, Is.Null, "lastRefusedAt");
            Assert.That(shown.Connection.FullName, Is.Null, "fullName");
            Assert.That(SecretEntropy.BytesOf(shown.Secret), Is.EqualTo(32), "bytes in the secret (OQ2: any encoding)");
        });
    }

    [Test, Category("AC1"), Category("AC3"), Category("TP-002"), Category("TC-PRS-011")]
    public async Task Should_AnswerTheSameAddressAndANewSecret_When_TheManagerConnectsAgain()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var repository = await Seed.RepositoryRowAsync(World.Company, solo.Id, "acme-solo", null, Cancellation);
        var connections = Flow.Connections(World.Manager.Token);
        var first = await connections.ConnectAsync(solo.Id, repository, HttpStatusCode.Created, Cancellation);
        var sealedFirst = (await Pulls.ConnectionAsync(World.Company, repository, Cancellation))!.Sealed;

        var second = await connections.ConnectAsync(solo.Id, repository, HttpStatusCode.OK, Cancellation);

        var sealedSecond = (await Pulls.ConnectionAsync(World.Company, repository, Cancellation))!.Sealed;
        Assert.Multiple(() =>
        {
            Assert.That(second.Connection.HookUrl, Is.EqualTo(first.Connection.HookUrl), "address");
            Assert.That(second.Secret, Is.Not.EqualTo(first.Secret), "secret");
            Assert.That(SecretEntropy.BytesOf(second.Secret), Is.EqualTo(32), "bytes in the new secret");
            Assert.That(sealedSecond, Is.Not.EqualTo(sealedFirst), "the stored, sealed secret changed");
            Assert.That(sealedSecond, Is.Not.EqualTo(Encoding.UTF8.GetBytes(second.Secret)), "the stored secret is not the plaintext");
        });
    }

    [Test, Category("AC1"), Category("AC2"), Category("TP-005"), Category("TC-PRS-011")]
    public async Task Should_NeverServeTheSecretAgain_When_TheConnectionIsListed()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");

        var response = await Flow.Connections(World.Manager.Token).ListRawAsync(solo.Id, Cancellation);

        var listed = ApiClient.Deserialize<List<GithubConnection>>(response);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            Assert.That(response.Content, Does.Not.Contain(hook.Secret), "the body");
            Assert.That(listed.Select(connection => connection.RepositoryId), Is.EqualTo(new[] { hook.RepositoryId }));
        });
    }

    [Test, Category("AC1"), Category("TP-010"), Category("TC-PRS-098")]
    public async Task Should_ListOnlyTheConnectedRepositories_When_AProjectHasTwoAndOneIsConnected()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");
        await Seed.RepositoryRowAsync(World.Company, solo.Id, "acme-unconnected", null, Cancellation);
        var yardList = await Flow.Connections(World.Manager.Token).ListAsync(World.Yard.Id, Cancellation);

        var listed = await Flow.Connections(World.Manager.Token).ListAsync(solo.Id, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(listed.Select(connection => connection.RepositoryId), Is.EqualTo(new[] { hook.RepositoryId }));
            Assert.That(yardList, Is.Empty, "a project with none");
        });
    }

    [Test, Category("AC1"), Category("AC3"), Category("TP-008"), Category("TC-PRS-083")]
    public async Task Should_KeepTwoAddressesAndTwoSecrets_When_TwoRepositoriesOfOneProjectAreConnected()
    {
        var yardApi = await Flow.ConnectAsync(World.Yard, "acme/yard-api");
        var yardWeb = await Flow.ConnectAsync(World.Yard, "acme/yard-web");
        var crossSigned = yardWeb with { Secret = yardApi.Secret };

        var listed = await Flow.Connections(World.Manager.Token).ListAsync(World.Yard.Id, Cancellation);
        var refused = await Flow.PingAsync(crossSigned);

        Assert.Multiple(() =>
        {
            Assert.That(listed, Has.Count.EqualTo(2));
            Assert.That(yardApi.Path, Is.Not.EqualTo(yardWeb.Path), "two addresses");
            Assert.That(yardApi.Secret, Is.Not.EqualTo(yardWeb.Secret), "two secrets");
            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), "one repository's secret on the other's address");
        });
    }

    [Test, Category("AC1"), Category("TP-003"), Category("TC-PRS-001")]
    public async Task Should_ShowTheInstantAndTheRepositoryName_When_AGoodPingArrives()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");

        var ping = await Flow.PingAsync(hook);

        var listed = (await Flow.Connections(World.Manager.Token).ListAsync(solo.Id, Cancellation)).Single();
        Assert.Multiple(() =>
        {
            Assert.That(ping.StatusCode, Is.EqualTo(HttpStatusCode.OK), ping.Content);
            Assert.That(listed.LastDeliveryAt, Is.EqualTo(TargetNow), "lastDeliveryAt");
            Assert.That(listed.FullName, Is.EqualTo("acme/solo"), "fullName");
            Assert.That(listed.LastRefusedAt, Is.Null, "lastRefusedAt");
        });
    }

    [Test, Category("AC1"), Category("AC3"), Category("TP-003"), Category("TC-PRS-002")]
    public async Task Should_Answer401AndLeaveTheConnectionUntouched_When_AnUnsignedPingArrives()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");
        var body = """{"zen":"Keep it logically awesome.","repository":{"full_name":"acme/solo"}}""";

        var response = await Flow.SendRawAsync(hook, "ping", body, null, "application/json");

        var stored = await Pulls.ConnectionAsync(World.Company, hook.RepositoryId, Cancellation);
        Assert.That(stored, Is.Not.Null, "github_connection row");
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), response.Content);
            Assert.That(stored!.LastDeliveryAt, Is.Null, "last_delivery_at");
            Assert.That(stored.FullName, Is.Null, "repository_full_name");
        });
    }

    [TestCase("Manager", "list", HttpStatusCode.OK)]
    [TestCase("Manager", "connect", HttpStatusCode.OK)]
    [TestCase("Manager", "disconnect", HttpStatusCode.NoContent)]
    [TestCase("ManagerAssistant", "list", HttpStatusCode.Forbidden)]
    [TestCase("ManagerAssistant", "connect", HttpStatusCode.Forbidden)]
    [TestCase("ManagerAssistant", "disconnect", HttpStatusCode.Forbidden)]
    [TestCase("Member", "list", HttpStatusCode.Forbidden)]
    [TestCase("Member", "connect", HttpStatusCode.Forbidden)]
    [TestCase("Member", "disconnect", HttpStatusCode.Forbidden)]
    [TestCase("MemberAssistant", "list", HttpStatusCode.Forbidden)]
    [TestCase("MemberAssistant", "connect", HttpStatusCode.Forbidden)]
    [TestCase("MemberAssistant", "disconnect", HttpStatusCode.Forbidden)]
    [TestCase("Ci", "list", HttpStatusCode.Forbidden)]
    [TestCase("Ci", "connect", HttpStatusCode.Forbidden)]
    [TestCase("Ci", "disconnect", HttpStatusCode.Forbidden)]
    [TestCase("NoGrant", "list", HttpStatusCode.NotFound)]
    [TestCase("NoGrant", "connect", HttpStatusCode.NotFound)]
    [TestCase("NoGrant", "disconnect", HttpStatusCode.NotFound)]
    [TestCase("Outsider", "list", HttpStatusCode.NotFound)]
    [TestCase("Outsider", "connect", HttpStatusCode.NotFound)]
    [TestCase("Outsider", "disconnect", HttpStatusCode.NotFound)]
    [TestCase("Anonymous", "list", HttpStatusCode.Unauthorized)]
    [TestCase("Anonymous", "connect", HttpStatusCode.Unauthorized)]
    [TestCase("Anonymous", "disconnect", HttpStatusCode.Unauthorized)]
    [Category("AC2"), Category("TP-004"), Category("TC-PRS-060"), Category("Q-1")]
    public async Task Should_AnswerTheStatusOfW7_When_AnActorTriesAnOperationOnAConnectedRepository(string who, string operation, HttpStatusCode expected)
    {
        // The CI credential is pinned to Yard: on any other project it reads 404, whatever it may do.
        var project = who == "Ci" ? World.Yard : await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(project, "acme/solo");
        var token = await TokenOfAsync(who);

        var response = await Flow.Connections(token).AttemptAsync(operation, project.Id, hook.RepositoryId, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(expected), $"{who} {operation}: {response.Content}");
    }

    [TestCase("Member", "connect")]
    [TestCase("MemberAssistant", "connect")]
    [TestCase("Ci", "connect")]
    [TestCase("NoGrant", "connect")]
    [TestCase("Anonymous", "connect")]
    [TestCase("Member", "disconnect")]
    [TestCase("MemberAssistant", "disconnect")]
    [TestCase("Ci", "disconnect")]
    [TestCase("NoGrant", "disconnect")]
    [TestCase("Anonymous", "disconnect")]
    [Category("AC2"), Category("TP-004"), Category("TC-PRS-060"), Category("Q-1")]
    public async Task Should_KeepTheConnectionAndItsSecret_When_ARefusedActorTriesToRotateOrDisconnect(string who, string operation)
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");
        var before = await Pulls.ConnectionAsync(World.Company, hook.RepositoryId, Cancellation);
        var token = await TokenOfAsync(who);

        var response = await Flow.Connections(token).AttemptAsync(operation, solo.Id, hook.RepositoryId, Cancellation);

        var after = await Pulls.ConnectionAsync(World.Company, hook.RepositoryId, Cancellation);
        Assert.That(after, Is.Not.Null, "the connection survives");
        Assert.Multiple(() =>
        {
            Assert.That((int)response.StatusCode, Is.GreaterThanOrEqualTo(400), $"{who} {operation} was not refused: {response.Content}");
            Assert.That(after!.Sealed, Is.EqualTo(before!.Sealed), "the sealed secret");
        });
    }

    [Test, Category("AC2"), Category("TP-006"), Category("TC-PRS-061")]
    public async Task Should_Answer404AndCreateNothing_When_TheRepositoryBelongsToAnotherProjectOfTheCompany()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var soloRepository = await Seed.RepositoryRowAsync(World.Company, solo.Id, "acme-solo", null, Cancellation);

        var response = await Flow.Connections(World.Manager.Token).ConnectRawAsync(World.Yard.Id, soloRepository, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        Assert.That(await Pulls.ConnectionCountAsync(World.Company, Cancellation), Is.Zero, "connections written");
    }

    [Test, Category("AC2"), Category("TP-006"), Category("TC-PRS-061")]
    public async Task Should_Answer404AndCreateNothing_When_AManagerOfAnotherCompanyConnectsARepository()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var soloRepository = await Seed.RepositoryRowAsync(World.Company, solo.Id, "acme-solo", null, Cancellation);

        var response = await Flow.Connections(World.Outsider.Token).ConnectRawAsync(solo.Id, soloRepository, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        Assert.That(await Pulls.ConnectionCountAsync(World.Company, Cancellation), Is.Zero, "connections written");
    }

    [Test, Category("AC2"), Category("TP-006"), Category("TC-PRS-061")]
    public async Task Should_Answer404AndCreateNothing_When_TheRepositoryIdIsUnknown()
    {
        var response = await Flow.Connections(World.Manager.Token).ConnectRawAsync(World.Yard.Id, Ids.NewId(), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        Assert.That(await Pulls.ConnectionCountAsync(World.Company, Cancellation), Is.Zero, "connections written");
    }

    [Test, Category("AC3"), Category("TP-007"), Category("TC-PRS-003")]
    public async Task Should_Answer204TwiceAndDropTheConnectionAndItsLookup_When_TheManagerDisconnects()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");
        var connections = Flow.Connections(World.Manager.Token);

        var first = await connections.DisconnectRawAsync(solo.Id, hook.RepositoryId, Cancellation);
        var second = await connections.DisconnectRawAsync(solo.Id, hook.RepositoryId, Cancellation);

        var connection = await Pulls.ConnectionAsync(World.Company, hook.RepositoryId, Cancellation);
        var lookup = await Pulls.LookupAsync(World.Company, hook.ConnectionId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), first.Content);
            Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), second.Content);
            Assert.That(connection, Is.Null, "github_connection row");
            Assert.That(lookup, Is.Null, "github_hook_lookup row");
        });
    }

    [Test, Category("AC1"), Category("AC2"), Category("TP-005"), Category("TP-110"), Category("TC-PRS-063"), Category("TC-PRS-089"), Category("Q-2")]
    public async Task Should_NameTheManagerAndNoSecret_When_ARepositoryIsConnectedRotatedAndDisconnected()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");
        var rotated = await Flow.RotateAsync(hook);
        await Flow.Connections(World.Manager.Token).DisconnectRawAsync(solo.Id, hook.RepositoryId, Cancellation);

        var entries = (await Pulls.AuditAsync(World.Company, solo.Id, Cancellation))
            .Where(entry => entry.Action.StartsWith("repository.github", StringComparison.Ordinal))
            .ToList();

        Assert.Multiple(() =>
        {
            Assert.That(
                entries.Select(entry => entry.Action).Take(2),
                Is.EqualTo(new[] { "repository.github_connected", "repository.github_secret_rotated" }));
            Assert.That(entries, Has.Count.EqualTo(3), "connect, rotate and disconnect each leave a row");
            Assert.That(entries.Select(entry => entry.ActorUserId), Is.All.EqualTo(World.Manager.Id), "actor");
            Assert.That(entries.Select(entry => entry.Changes), Has.None.Contain(hook.Secret), "first secret in an audit row");
            Assert.That(entries.Select(entry => entry.Changes), Has.None.Contain(rotated.Secret), "second secret in an audit row");
        });
    }

    [Test, Category("AC1"), Category("AC18"), Category("TP-030"), Category("TC-PRS-088")]
    public async Task Should_ShowTheNewNameAndKeepTheOldLinkName_When_TheRepositoryIsRenamedOnGitHub()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var hook = await Flow.ConnectAsync(solo, "acme/solo");
        var key = await Flow.TaskInAsync(solo, "To do");
        var renamed = hook with { FullName = "acme/solo-renamed" };
        await Flow.DeliverAsync(hook, hook.Opened(1, $"{key} first", 1));

        await Flow.DeliverAsync(renamed, renamed.Opened(2, $"{key} second", 2));

        var listed = (await Flow.Connections(World.Manager.Token).ListAsync(solo.Id, Cancellation)).Single();
        var links = await Flow.LinksAsync(key);
        Assert.Multiple(() =>
        {
            Assert.That(listed.FullName, Is.EqualTo("acme/solo-renamed"), "fullName");
            Assert.That(links.Select(link => (link.Number, link.RepositoryName)), Is.EqualTo(new[] { (1, "acme/solo"), (2, "acme/solo-renamed") }));
        });
    }
}

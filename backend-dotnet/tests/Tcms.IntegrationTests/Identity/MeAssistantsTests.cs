using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Dtos;

namespace Tcms.IntegrationTests.Identity;

/// <summary>
/// <c>/me/assistants</c>: a credential a caller issues for themselves. Connecting one costs no permission (a Test
/// Engineer's <c>201</c>, while <c>/api-tokens</c> still refuses them), the server always sets an expiry, the token
/// carries Agent and never its owner's role, and the list and the revoke are the caller's own rows. Ported from
/// <c>backend/src/test/java/com/tcms/identity/MeAssistantsTest.java</c>; its nested groups (Connecting, TheCap,
/// OwnRowsOnly) are the name prefixes' subjects here.
/// </summary>
/// <remarks>
/// <para>The Java class stood on <c>TrackerEndpointTestBase</c> over a real database; this is HTTP over seeded rows on
/// either backend. Each test has its own Acme with Atlas and Beacon (each with its project defaults), a Test Lead on
/// both, and a Test Engineer on Atlas.</para>
/// <para>Where the Java proved a credential's reach with <c>GET /issues?projectId=</c> (plan 030), this asks
/// <c>GET /projects/{projectId}</c> (B7): same answers — <c>200</c> in scope, <c>404</c> outside it, <c>401</c> once
/// revoked — on an operation this plan ports (026 D18, after D12). The two tests whose subject is an issue — the
/// owner's <c>issue:delete</c> the token must not carry, and the <c>issue.created</c> attribution — keep the Java's
/// requests and carry <c>Awaits-030</c> (D3). One anonymous-<c>401</c> case is added.</para>
/// </remarks>
[TestFixture]
[Category("BothBackends")]
public sealed class MeAssistantsTests : BothBackendsTest
{
    private const string AssistantName = "claude-code";

    private Guid acme;
    private Guid atlas;
    private Guid beacon;
    private Guid devId;
    private string lead = string.Empty;
    private string dev = string.Empty;

    [SetUp]
    public async Task SeedTheCompany()
    {
        acme = await Seed.NamedCompanyAsync("Acme", Cancellation);
        atlas = await Seed.NamedProjectAsync(acme, "ASTA", "Atlas", Cancellation);
        beacon = await Seed.NamedProjectAsync(acme, "ASTB", "Beacon", Cancellation);
        await Seed.ProjectDefaultsAsync(acme, atlas, Cancellation);
        await Seed.ProjectDefaultsAsync(acme, beacon, Cancellation);

        var leadId = await Seed.ActiveMemberAsync(acme, "assistants-lead", "Leonora Lead", Cancellation);
        devId = await Seed.ActiveMemberAsync(acme, "assistants-dev", "D. Developer", Cancellation);
        await Seed.ProjectGrantAsync(acme, RoleIds.TestLead, leadId, atlas, Cancellation);
        await Seed.ProjectGrantAsync(acme, RoleIds.TestLead, leadId, beacon, Cancellation);
        await Seed.ProjectGrantAsync(acme, RoleIds.TestEngineer, devId, atlas, Cancellation);

        lead = await IssuedSessionAsync(leadId, acme);
        dev = await IssuedSessionAsync(devId, acme);
    }

    [Test]
    public async Task Connecting_Should_IssueTheSecretWithALocation_When_ATestEngineerConnects()
    {
        var response = await Api.Assistants(dev).ConnectRawAsync(new AssistantInput(AssistantName, atlas), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
        var issued = ApiClient.Deserialize<IssuedAssistant>(response);
        Assert.Multiple(() =>
        {
            Assert.That(issued.Secret, Does.StartWith(SecretMint.ApiTokenPrefix));
            Assert.That(issued.Assistant.Name, Is.EqualTo(AssistantName));
            Assert.That(issued.Assistant.ProjectKey, Is.EqualTo("ASTA"));
            Assert.That(
                response.Headers?.FirstOrDefault(header => header.Name == "Location")?.Value,
                Is.EqualTo($"/api/v1/me/assistants/{issued.Assistant.Id:D}"));
        });
    }

    [Test]
    public async Task Connecting_Should_StillBeRefusedByTheAdministrativeSurface_When_TheSameCallerIssuesThere()
    {
        var response = await Api.ApiTokens(dev).IssueRawAsync(new ApiTokenInput(null, AssistantName, null, RoleIds.Agent), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), "the two gates differ by decision");
    }

    [Test]
    public async Task Connecting_Should_LeaveProjectAndKeyNull_When_NoProjectIsNamed()
    {
        var issued = await Api.Assistants(dev).ConnectAsync(new AssistantInput("everywhere", null), HttpStatusCode.Created, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(issued.Assistant.ProjectId, Is.Null);
            Assert.That(issued.Assistant.ProjectKey, Is.Null);
        });
    }

    [Test]
    public async Task Connecting_Should_SetAnExpiry_When_TheFormAskedForNone()
    {
        var issued = await Api.Assistants(dev).ConnectAsync(new AssistantInput(AssistantName, atlas), HttpStatusCode.Created, Cancellation);

        var row = await Identity.ApiTokenAsync(acme, issued.Assistant.Id, Cancellation);

        Assert.That(row?.ExpiresAt, Is.Not.Null, "an Agent token must expire, and this surface never asks");
    }

    [Test]
    public async Task Connecting_Should_FileAFieldErrorOnName_When_TheNameIsBlank()
    {
        var response = await Api.Assistants(dev).ConnectRawAsync(new AssistantInput("  ", null), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.FieldErrors(response, "name"), Is.Not.Empty, response.Content);
    }

    [Test]
    public async Task Connecting_Should_AnswerNotFound_When_TheProjectIsOutsideThisCompany()
    {
        var response = await Api.Assistants(dev).ConnectRawAsync(new AssistantInput(AssistantName, Ids.NewId()), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "not 403");
    }

    [Test]
    public async Task Connecting_Should_AnswerUnauthorized_When_TheConnectIsAnonymous()
    {
        var response = await Api.Assistants(string.Empty).ConnectRawAsync(new AssistantInput(AssistantName, atlas), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task TheCap_Should_ReadTheScopedProject_When_TheSecretIsTheBearer()
    {
        var issued = await Api.Assistants(dev).ConnectAsync(new AssistantInput(AssistantName, atlas), HttpStatusCode.Created, Cancellation);

        var response = await Api.Projects(issued.Secret).GetRawAsync(atlas, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
    }

    [Test]
    public async Task TheCap_Should_ReachNothingInAnotherProject_When_TheOwnerCouldSeeIt()
    {
        var issued = await Api.Assistants(lead).ConnectAsync(new AssistantInput(AssistantName, atlas), HttpStatusCode.Created, Cancellation);

        var inScope = await Api.Projects(issued.Secret).GetRawAsync(atlas, Cancellation);
        var outOfScope = await Api.Projects(issued.Secret).GetRawAsync(beacon, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(inScope.StatusCode, Is.EqualTo(HttpStatusCode.OK), inScope.Content);
            Assert.That(outOfScope.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "the lead sees Beacon; the token's scope does not");
        });
    }

    [Test]
    [Category("Awaits-030")]
    public async Task TheCap_Should_RefuseTheTokenAndAllowTheOwner_When_ATestLeadsAssistantDeletesAnIssue()
    {
        var task = await Api.Issues(lead).TypeIdAsync(atlas, "Task", Cancellation);
        var key = await Api.Issues(lead).CreateAsync(new IssueDraftDto { ProjectId = atlas, TypeId = task, Title = "Something to delete" }, Cancellation);
        var issued = await Api.Assistants(lead).ConnectAsync(new AssistantInput(AssistantName, atlas), HttpStatusCode.Created, Cancellation);

        var throughTheToken = await Api.Issues(issued.Secret).DeleteRawAsync(key, Cancellation);
        var throughTheOwner = await Api.Issues(lead).DeleteRawAsync(key, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(throughTheToken.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), "the token carries Agent, not its owner's role");
            Assert.That(throughTheOwner.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), throughTheOwner.Content);
        });
    }

    [Test]
    [Category("Awaits-030")]
    public async Task TheCap_Should_AttributeTheActToThePersonViaTheAssistant_When_TheTokenFilesAnIssue()
    {
        var task = await Api.Issues(lead).TypeIdAsync(atlas, "Task", Cancellation);
        var issued = await Api.Assistants(dev).ConnectAsync(new AssistantInput(AssistantName, atlas), HttpStatusCode.Created, Cancellation);

        await Api.Issues(issued.Secret).CreateAsync(new IssueDraftDto { ProjectId = atlas, TypeId = task, Title = "Filed by the agent" }, Cancellation);

        var rows = await Access.AuditRowsAsync(acme, "issue.created", Cancellation);
        Assert.That(
            rows.Select(row => (row.ActorUserId, row.ActorTokenId)),
            Is.EqualTo(new[] { ((Guid?)devId, (Guid?)issued.Assistant.Id) }),
            "<person>, via <assistant>");
    }

    [Test]
    public async Task OwnRowsOnly_Should_ListOnlyTheCallersOwnWithNoSecret_When_TwoPeopleConnected()
    {
        var issued = await Api.Assistants(dev).ConnectAsync(new AssistantInput(AssistantName, atlas), HttpStatusCode.Created, Cancellation);
        await Api.Assistants(lead).ConnectAsync(new AssistantInput("leads-own", atlas), HttpStatusCode.Created, Cancellation);

        var response = await Api.Assistants(dev).ListRawAsync(Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var listed = ApiClient.Deserialize<List<Assistant>>(response);
        Assert.Multiple(() =>
        {
            Assert.That(listed.Select(assistant => assistant.Name), Is.EqualTo(new[] { AssistantName }));
            Assert.That(response.Content, Does.Not.Contain(issued.Secret));
            Assert.That(response.Content, Does.Not.Contain("\"secret\""));
        });
    }

    [Test]
    public async Task OwnRowsOnly_Should_AnswerNoContentTwiceAndStopTheSecret_When_ItIsRevoked()
    {
        var issued = await Api.Assistants(dev).ConnectAsync(new AssistantInput(AssistantName, atlas), HttpStatusCode.Created, Cancellation);

        var first = await Api.Assistants(dev).RevokeRawAsync(issued.Assistant.Id, Cancellation);
        var second = await Api.Assistants(dev).RevokeRawAsync(issued.Assistant.Id, Cancellation);

        var read = await Api.Projects(issued.Secret).GetRawAsync(atlas, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), first.Content);
            Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), second.Content);
            Assert.That(read.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), "the secret stops working");
        });
    }

    [Test]
    public async Task OwnRowsOnly_Should_KeepTheAssistantListedWithItsRevocation_When_ItIsRevoked()
    {
        var issued = await Api.Assistants(dev).ConnectAsync(new AssistantInput(AssistantName, atlas), HttpStatusCode.Created, Cancellation);
        var revoke = await Api.Assistants(dev).RevokeRawAsync(issued.Assistant.Id, Cancellation);

        var listed = await Api.Assistants(dev).ListAsync(Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(revoke.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), revoke.Content);
            Assert.That(listed, Has.Count.EqualTo(1));
            Assert.That(listed.Single().RevokedAt, Is.Not.Null, "its acts stay on the history, so the row stays too");
        });
    }

    [Test]
    public async Task OwnRowsOnly_Should_AnswerNotFoundAndLeaveItLive_When_SomebodyElsesIsRevoked()
    {
        var leads = await Api.Assistants(lead).ConnectAsync(new AssistantInput("leads-own", atlas), HttpStatusCode.Created, Cancellation);

        var response = await Api.Assistants(dev).RevokeRawAsync(leads.Assistant.Id, Cancellation);

        var read = await Api.Projects(leads.Secret).GetRawAsync(atlas, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
            Assert.That(read.StatusCode, Is.EqualTo(HttpStatusCode.OK), "the lead's assistant still works");
        });
    }
}

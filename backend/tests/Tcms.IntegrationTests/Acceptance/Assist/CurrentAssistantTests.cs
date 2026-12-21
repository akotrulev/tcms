using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Assist;

/// <summary>AC23, and the revoke half of AC22: <c>/me/assistants/current</c>, the gateway's proof of a connection.</summary>
[TestFixture]
public sealed class CurrentAssistantTests : AssistTest
{
    [Test, Category("AC23"), Category("TP-046")]
    public async Task Should_NameTheCallingAssistantToken()
    {
        var issued = await AssistantAsync(World.Mara, World.Alpha);

        var response = await Ai.Assist(issued.Secret).CurrentRawAsync(Cancellation);

        Expect(response, HttpStatusCode.OK);
        var current = ApiClient.Deserialize<CurrentAssistant>(response);
        Assert.Multiple(() =>
        {
            Assert.That(current.TokenId, Is.EqualTo(issued.Assistant.Id));
            Assert.That(current.Name, Is.EqualTo(issued.Assistant.Name));
            Assert.That(current.ProjectId, Is.EqualTo(World.Alpha));
        });
    }

    [Category("AC23"), Category("TP-047")]
    [TestCase("session")]
    [TestCase("ci")]
    [TestCase("in-app")]
    [TestCase("server agent")]
    public async Task Should_Answer403_When_TheCallerIsNotAnAssistantToken(string caller)
    {
        var token = caller switch
        {
            "session" => await SessionAsync(World.Mara),
            "ci" => await CiTokenAsync(World.Alpha),
            "in-app" => (await OpenSessionAsync(World.Mara, null)).Token,
            _ => await AgentCredentialAsync(),
        };

        var response = await Ai.Assist(token).CurrentRawAsync(Cancellation);

        Expect(response, HttpStatusCode.Forbidden);
    }

    [Category("AC23"), Category("TP-047")]
    [TestCase("unknown")]
    [TestCase("revoked")]
    [TestCase("expired")]
    public async Task Should_Answer401_When_TheTokenNoLongerOpensAnything(string state)
    {
        var issued = await AssistantAsync(World.Mara, null);
        var token = issued.Secret;
        if (state == "unknown")
        {
            token = SecretMint.ApiToken().Secret;
        }
        else if (state == "revoked")
        {
            Expect(
                await Ai.Assistants(await SessionAsync(World.Mara)).RevokeRawAsync(issued.Assistant.Id, Cancellation),
                HttpStatusCode.NoContent);
        }
        else
        {
            await Seed.ExpireApiTokenAsync(World.Company, issued.Assistant.Id, Now.AddMinutes(-1), Cancellation);
        }

        var response = await Ai.Assist(token).CurrentRawAsync(Cancellation);

        Expect(response, HttpStatusCode.Unauthorized);
    }

    [Test, Category("AC22"), Category("TP-048")]
    public async Task Should_StopTheAssistantsNextCall_When_ItRevokesItself()
    {
        var mine = await AssistantAsync(World.Mara, null);
        var other = await AssistantAsync(World.Mara, World.Alpha);

        var revoke = await Ai.Assist(mine.Secret).RevokeCurrentRawAsync(Cancellation);
        var next = await Ai.Projects(mine.Secret).ListRawAsync(Cancellation);
        var untouched = await Ai.Projects(other.Secret).ListRawAsync(Cancellation);

        Expect(revoke, HttpStatusCode.NoContent);
        Expect(next, HttpStatusCode.Unauthorized);
        Expect(untouched, HttpStatusCode.OK);
    }

    [Test, Category("AC22"), Category("TP-048")]
    public async Task Should_Answer403AndRevokeNothing_When_ASessionRevokesTheCurrentAssistant()
    {
        var mine = await AssistantAsync(World.Mara, null);

        var response = await Ai.Assist(await SessionAsync(World.Mara)).RevokeCurrentRawAsync(Cancellation);
        var still = await Ai.Projects(mine.Secret).ListRawAsync(Cancellation);

        Expect(response, HttpStatusCode.Forbidden);
        Expect(still, HttpStatusCode.OK);
    }

    [Category("AC21"), Category("AC22"), Category("TP-049")]
    [TestCase(true)]
    [TestCase(false)]
    public async Task Should_ReportTheProjectAConnectionIsPinnedTo(bool pinned)
    {
        var issued = await AssistantAsync(World.Mara, pinned ? World.Alpha : null);

        var response = await Ai.Assist(issued.Secret).CurrentRawAsync(Cancellation);

        Expect(response, HttpStatusCode.OK);
        Assert.That(ApiClient.Deserialize<CurrentAssistant>(response).ProjectId, Is.EqualTo(pinned ? World.Alpha : (Guid?)null));
    }

    // TP-050 records a boundary rather than a protection: "read only" is the gateway's, and the token itself writes over REST
    // with a Member's reach (OQ22). S1 reviews the sealed token's custody.
    [Test, Category("AC21"), Category("TP-050")]
    public async Task Should_CarryAMembersReachOverRest_Because_ReadOnlyIsTheGatewaysProperty()
    {
        var bot = (await AssistantAsync(World.Mara, World.Alpha)).Secret;
        var proof = await Ai.Assist(bot).CurrentRawAsync(Cancellation);
        var story = await Ai.Issues(bot).TypeIdAsync(World.Alpha, "Story", Cancellation);

        var write = await Ai.Issues(bot).CreateRawAsync(
            IssueBodies.New(World.Alpha, story, "Written by the token"), null, Cancellation);

        Expect(proof, HttpStatusCode.OK);
        Expect(write, HttpStatusCode.Created);
    }
}

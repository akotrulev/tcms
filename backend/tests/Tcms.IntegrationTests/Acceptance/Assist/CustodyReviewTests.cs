using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Assist;

/// <summary>
/// Plan 039 S1, finding F2 of <c>docs/security/039-custody-review.md</c>: only a signed-in person connects an assistant. A
/// token that could mint one would leave its project, and the child would outlive the parent's revocation.
/// </summary>
[TestFixture]
public sealed class CustodyReviewTests : AssistTest
{
    [Category("AC22"), Category("AC23"), Category("TP-206")]
    [TestCase("bound assistant token")]
    [TestCase("unbound assistant token")]
    [TestCase("ci")]
    [TestCase("in-app")]
    [TestCase("server agent")]
    public async Task Should_Answer403_When_ACredentialThatIsNotASessionConnectsAnAssistant(string caller)
    {
        var token = caller switch
        {
            "bound assistant token" => (await AssistantAsync(World.Mara, World.Alpha)).Secret,
            "unbound assistant token" => (await AssistantAsync(World.Mara, null)).Secret,
            "ci" => await CiTokenAsync(World.Alpha),
            "in-app" => (await OpenSessionAsync(World.Mara, World.Alpha)).Token,
            _ => await AgentCredentialAsync(),
        };

        var response = await Ai.Assistants(token).ConnectRawAsync(
            new AssistantInput($"child-{Ids.NewId():N}", null), Cancellation);

        Expect(response, HttpStatusCode.Forbidden);
    }
}

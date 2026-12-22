using System.Net;
using RestSharp;
using Tcms.IntegrationTests.Acceptance.Assist;

namespace Tcms.IntegrationTests.Auth;

/// <summary>
/// Plan 039 B2: a credential narrower than its owner must not be exchanged for the owner's session or password, and two
/// first assistant sessions at once make one token row.
/// </summary>
[TestFixture]
public sealed class SessionOnlyTests : AssistTest
{
    [TestCase("/api/v1/me/sign-out-others", "assistant token")]
    [TestCase("/api/v1/me/sign-out-others", "in-app")]
    [TestCase("/api/v1/me/password", "assistant token")]
    [TestCase("/api/v1/me/password", "in-app")]
    public async Task Should_Answer403_When_ACredentialAsksForWhatOnlyASessionMayDo(string path, string caller)
    {
        var token = caller == "in-app"
            ? (await OpenSessionAsync(World.Milo, null)).Token
            : (await AssistantAsync(World.Milo, null)).Secret;

        var response = await Ai.Operations(token).SendJsonRawAsync(
            Method.Post, path, """{"newPassword":"A-long-password-1!"}""", Cancellation);

        Expect(response, HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task Should_KeepOneTokenRow_When_TheFirstSessionsAreOpenedAtOnce()
    {
        var session = await SessionAsync(World.Milo);

        var answers = await Task.WhenAll(Enumerable.Range(0, 6)
            .Select(_ => Ai.Assist(session).OpenSessionRawAsync(World.Alpha.ToString("D"), Cancellation)));

        Assert.That(answers.Select(answer => answer.StatusCode), Is.All.EqualTo(HttpStatusCode.OK));
        Assert.That(await Rows.TokensAsync(World.Company, "IN_APP_ASSISTANT", Cancellation), Has.Count.EqualTo(1));
    }
}

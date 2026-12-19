using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// GitHub's two hosts in this process (plan 026 Q2): the web host's token exchange
/// (<c>POST /login/oauth/access_token</c>) and the API's <c>GET /user</c> and <c>GET /user/emails</c> — the three calls
/// the Java <c>GithubUserClient</c> makes. Its <see cref="Origin"/> stands for both <c>https://github.com</c> and
/// <c>https://api.github.com</c>, under <c>Tcms:Auth:Social:Github:WebBaseUrl</c> and <c>…:ApiBaseUrl</c>; the authorize
/// URL stays <c>https://github.com/login/oauth/authorize</c>, since nothing fetches it.
/// </summary>
/// <remarks>
/// The Java <c>SocialLoginServiceTest</c> replaced <c>GithubUserClient</c> with a Mockito bean; this double puts the
/// client itself under test. GitHub's <c>id</c> is a number, so a subject here is one.
/// </remarks>
public sealed class StubGithub : IAsyncDisposable
{
    private const string AccessToken = "stub-github-access-token";

    private readonly Lock assertionLock = new();
    private InProcessHttpsServer? server;
    private GithubAssertion? assertion;

    private StubGithub()
    {
    }

    public Uri Origin => (server ?? throw new InvalidOperationException("The stub is not started.")).Origin;

    public static async Task<StubGithub> StartAsync(Target target, CancellationToken cancellationToken)
    {
        var github = new StubGithub();
        github.server = await InProcessHttpsServer.StartAsync(target, github.Map, cancellationToken);
        return github;
    }

    /// <summary>A fresh GitHub user id, as the subject a test links and asserts.</summary>
    public static string NewSubject() =>
        (System.Security.Cryptography.RandomNumberGenerator.GetInt32(1, int.MaxValue) + 10_000_000_000L).ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>The person the next exchange vouches for: <paramref name="subject"/>, with a verified primary email.</summary>
    public void WillAssert(string subject, string name, string email)
    {
        lock (assertionLock)
        {
            assertion = new GithubAssertion(long.Parse(subject, System.Globalization.CultureInfo.InvariantCulture), name, email);
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (server is not null)
        {
            await server.DisposeAsync();
        }
    }

    private GithubAssertion? Current()
    {
        lock (assertionLock)
        {
            return assertion;
        }
    }

    private void Map(WebApplication app)
    {
        app.MapPost("/login/oauth/access_token", () => Current() is null
            ? Results.Text("{\"error\":\"bad_verification_code\"}", "application/json")
            : Results.Text(
                JsonSerializer.Serialize(new Dictionary<string, string>
                {
                    ["access_token"] = AccessToken,
                    ["token_type"] = "bearer",
                    ["scope"] = "read:user,user:email",
                }),
                "application/json"));
        app.MapGet("/user", (HttpRequest request) => Authorized(request) && Current() is { } person
            ? Results.Text(
                JsonSerializer.Serialize(new Dictionary<string, object>
                {
                    ["id"] = person.Id,
                    ["login"] = $"user{person.Id}",
                    ["name"] = person.Name,
                }),
                "application/json")
            : Results.StatusCode(StatusCodes.Status401Unauthorized));
        app.MapGet("/user/emails", (HttpRequest request) => Authorized(request) && Current() is { } person
            ? Results.Text(
                JsonSerializer.Serialize(new[]
                {
                    new Dictionary<string, object> { ["email"] = person.Email, ["primary"] = true, ["verified"] = true },
                }),
                "application/json")
            : Results.StatusCode(StatusCodes.Status401Unauthorized));
    }

    private static bool Authorized(HttpRequest request) =>
        string.Equals(request.Headers.Authorization.ToString(), $"Bearer {AccessToken}", StringComparison.Ordinal);

    private sealed record GithubAssertion(long Id, string Name, string Email);
}

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// An OIDC issuer in this process — the Java <c>StubIssuer</c>. Serves the three documents the flow reads
/// (<c>/.well-known/openid-configuration</c>, <c>/jwks</c>, <c>/token</c>), signs RS256 with a key made per instance,
/// and can be told to misbehave: the wrong <c>nonce</c>, another <c>iss</c>, another <c>aud</c>.
/// </summary>
/// <remarks>
/// HTTPS, through <see cref="InProcessHttpsServer"/>, so the backend's https gate on an issuer is met rather than
/// exempted (plan 026 D14). <c>iat</c> and <c>exp</c> come from <paramref name="clock"/>, the target's clock — the .NET
/// host's is a fake one — so the token is fresh to the server that checks it.
/// </remarks>
public sealed class StubOidcIssuer : IAsyncDisposable
{
    private const string KeyId = "stub";

    private readonly RSA key = RSA.Create(2048);
    private readonly TimeProvider clock;
    private readonly Lock pendingLock = new();
    private InProcessHttpsServer? server;
    private Dictionary<string, object>? pending;

    private StubOidcIssuer(TimeProvider clock)
    {
        this.clock = clock;
    }

    /// <summary>The issuer identifier, which is also the discovery base: <c>https://host:port</c>.</summary>
    public string Issuer => (server ?? throw new InvalidOperationException("The issuer is not started.")).Origin.ToString().TrimEnd('/');

    public static async Task<StubOidcIssuer> StartAsync(Target target, TimeProvider clock, CancellationToken cancellationToken)
    {
        var issuer = new StubOidcIssuer(clock);
        issuer.server = await InProcessHttpsServer.StartAsync(target, issuer.Map, cancellationToken);
        return issuer;
    }

    /// <summary>
    /// The claims the next token exchange answers with. The <paramref name="nonce"/> is the caller's to choose: the
    /// passing case reads it out of the authorize redirect, which is the only way to prove the service hands the
    /// verifier the attempt's own nonce (the Java §217 FD-11).
    /// </summary>
    public void WillIssue(string clientId, string subject, string email, bool emailVerified, string nonce)
    {
        var now = clock.GetUtcNow();
        var claims = new Dictionary<string, object>
        {
            ["iss"] = Issuer,
            ["aud"] = clientId,
            ["sub"] = subject,
            ["email"] = email,
            ["email_verified"] = emailVerified,
            ["nonce"] = nonce,
            ["iat"] = now.ToUnixTimeSeconds(),
            ["exp"] = now.AddMinutes(5).ToUnixTimeSeconds(),
        };
        lock (pendingLock)
        {
            pending = claims;
        }
    }

    /// <summary>The pending token claims to be from <paramref name="issuer"/> instead.</summary>
    public void ClaimsToBeFrom(string issuer)
    {
        lock (pendingLock)
        {
            (pending ?? throw new InvalidOperationException("WillIssue first."))["iss"] = issuer;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (server is not null)
        {
            await server.DisposeAsync();
        }

        key.Dispose();
    }

    private void Map(WebApplication app)
    {
        app.MapGet("/.well-known/openid-configuration", () => Results.Text(
            JsonSerializer.Serialize(new Dictionary<string, string>
            {
                ["issuer"] = Issuer,
                ["authorization_endpoint"] = $"{Issuer}/authorize",
                ["token_endpoint"] = $"{Issuer}/token",
                ["jwks_uri"] = $"{Issuer}/jwks",
            }),
            "application/json"));
        app.MapGet("/jwks", () =>
        {
            var parameters = key.ExportParameters(false);
            return Results.Text(
                JsonSerializer.Serialize(new Dictionary<string, object>
                {
                    ["keys"] = new[]
                    {
                        new Dictionary<string, string>
                        {
                            ["kty"] = "RSA",
                            ["use"] = "sig",
                            ["alg"] = "RS256",
                            ["kid"] = KeyId,
                            ["n"] = Base64Url(parameters.Modulus!),
                            ["e"] = Base64Url(parameters.Exponent!),
                        },
                    },
                }),
                "application/json");
        });
        app.MapPost("/token", () =>
        {
            Dictionary<string, object>? claims;
            lock (pendingLock)
            {
                claims = pending;
            }

            return claims is null
                ? Results.Text("{\"error\":\"invalid_grant\"}", "application/json", statusCode: StatusCodes.Status400BadRequest)
                : Results.Text(
                    JsonSerializer.Serialize(new Dictionary<string, string>
                    {
                        ["access_token"] = "stub",
                        ["token_type"] = "Bearer",
                        ["id_token"] = Sign(claims),
                    }),
                    "application/json");
        });
    }

    private string Sign(Dictionary<string, object> claims)
    {
        var header = Base64Url(JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, string>
        {
            ["alg"] = "RS256",
            ["typ"] = "JWT",
            ["kid"] = KeyId,
        }));
        var payload = Base64Url(JsonSerializer.SerializeToUtf8Bytes(claims));
        var signature = key.SignData(Encoding.ASCII.GetBytes($"{header}.{payload}"), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        return $"{header}.{payload}.{Base64Url(signature)}";
    }

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}

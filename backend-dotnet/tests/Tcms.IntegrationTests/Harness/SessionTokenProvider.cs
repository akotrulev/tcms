using System.Net;
using System.Security.Cryptography;
using Tcms.IntegrationTests.Harness.Dtos;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// A session token for a test, issued the one way a real client gets one: an account seeded by
/// <see cref="Seed.SignInUserAsync"/> with a password random per call, signed in through <c>POST /auth/login</c>.
/// </summary>
/// <remarks>
/// The .NET target has no authentication until plan 2 — its sign-in answers <c>501</c> and nothing it serves asks
/// for a credential — so for it the token is <c>string.Empty</c>, anonymous (plan 025 D33). Plan 2 removes the
/// branch, and every BothBackends test then signs in on both targets.
/// </remarks>
public static class SessionTokenProvider
{
    public static async Task<string> SignInAsync(Target target, Seed seed, ApiClient api, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(seed);
        ArgumentNullException.ThrowIfNull(api);
        if (target.IsDotnet)
        {
            return string.Empty;
        }

        var password = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        var email = await seed.SignInUserAsync(password, cancellationToken);
        var session = await api.Auth.LoginAsync(
            new LoginRequestDto { Email = email, Password = password }, HttpStatusCode.OK, cancellationToken);
        return session.Token;
    }
}

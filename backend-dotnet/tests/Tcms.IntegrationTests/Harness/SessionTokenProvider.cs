using System.Net;
using System.Security.Cryptography;
using Tcms.IntegrationTests.Harness.Dtos;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// A session token for a test, issued the one way a real client gets one: an account seeded by
/// <see cref="Seed.SignInUserAsync"/> with a password random per call, signed in through <c>POST /auth/login</c>.
/// </summary>
/// <remarks>
/// The same on both targets since plan 026 Q1, which deleted the .NET branch that answered <c>string.Empty</c>
/// (plan 025 D33): until B3 ports the sign-in, the .NET target answers it <c>501</c>, and a test that signs in is
/// red there for that reason.
/// </remarks>
public static class SessionTokenProvider
{
    public static async Task<string> SignInAsync(Target target, Seed seed, ApiClient api, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(seed);
        ArgumentNullException.ThrowIfNull(api);
        var password = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        var email = await seed.SignInUserAsync(password, cancellationToken);
        var session = await api.Auth.LoginAsync(
            new LoginRequestDto { Email = email, Password = password }, HttpStatusCode.OK, cancellationToken);
        return session.Token;
    }

    /// <summary>A session for a seeded <paramref name="account"/>, issued by the same <c>POST /auth/login</c> with the account's own password.</summary>
    public static Task<string> SignInAsync(SeededAccount account, ApiClient api, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(api);
        return api.Auth.SessionForAsync(account, cancellationToken);
    }
}

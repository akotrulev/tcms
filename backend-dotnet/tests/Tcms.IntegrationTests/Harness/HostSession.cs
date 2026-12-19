using Tcms.Http;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// A session for a person of a <see cref="DotnetOnlyTest"/>, signed with the shared host's key at its frozen clock — what
/// <c>BothBackendsTest.IssuedSessionAsync</c> is for the other base class.
/// </summary>
public static class HostSession
{
    private static readonly UuidV7IdGenerator TokenIds = new(TimeProvider.System);

    public static async Task<string> ForAsync(string ownerConnectionString, Guid userId, Guid companyId, CancellationToken cancellationToken)
    {
        var suite = SuiteSetup.Current;
        var now = suite.Now();
        var version = await new IdentityProbe(ownerConnectionString).PermissionVersionAsync(userId, cancellationToken);
        return SessionTokenForger.Sign(
            suite.SessionSigningKey(),
            new SessionClaims(SessionTokenForger.Issuer, userId, companyId, version, TokenIds.NewId(), now, now.AddHours(1)));
    }
}

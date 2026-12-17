using Microsoft.Extensions.Logging;
using Tcms.Identity;
using Tcms.Tenancy.Persistence;

namespace Tcms.Auth;

/// <summary>
/// Email and password in, a session out — the Java <c>AuthenticationService</c>.
/// </summary>
/// <remarks>
/// <para><b>Every failure is the same failure.</b> Unknown address, wrong password, INVITED, DEACTIVATED: one null, one
/// message. Anything finer turns the form into a directory of who has an account here, and email is unique instance-wide,
/// so that directory would span every client.</para>
/// <para><b>And costs the same time.</b> A miss verifies against <see cref="DummyHash"/> rather than returning early, and
/// the password is verified before the status is read: bcrypt at cost 12 is two orders of magnitude slower than a missed
/// row lookup, and the difference is readable with a stopwatch.</para>
/// <para>The company is chosen server-side from the account's own memberships — never offered on the form, which would
/// publish the client roster to anyone who loaded it. None is a legitimate answer: an Instance Admin who has provisioned
/// nothing signs in to the instance scope.</para>
/// </remarks>
internal sealed partial class PasswordSignIn(
    IAppUserRepository users,
    ICompanyMembershipRepository memberships,
    PasswordHasher hasher,
    SessionTokens tokens,
    TcmsDbContext db,
    TimeProvider time,
    ILogger<PasswordSignIn> logger)
{
    /// <summary>
    /// A real cost-12 bcrypt hash of a value nobody knows — the Java's, verbatim — verified against when there is no
    /// account, so a miss costs what a real verification costs.
    /// </summary>
    public const string DummyHash = "{bcrypt}$2a$12$C6UzMDM.H6dfI/f/IKcEe.LWnLKQXWXqW1LnHSLK7bTQ1EDNjJ6nO";

    /// <returns>The session, or null for <em>any</em> reason the sign-in did not succeed.</returns>
    public async Task<SignedIn?> AuthenticateAsync(string email, string password, bool rememberMe, CancellationToken cancellationToken)
    {
        var found = string.IsNullOrWhiteSpace(email) ? null : await users.FindByEmailAsync(email.Trim(), cancellationToken);
        var hash = found?.PasswordHash;
        var matches = hasher.Matches(password, hash ?? DummyHash);
        if (found is null || hash is null || !matches || !found.IsActive)
        {
            LogRefused(logger);
            return null;
        }

        found.RecordLogin(time.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        var companyIds = await memberships.FindCompanyIdsForUserAsync(found.Id, cancellationToken);
        Guid? companyId = companyIds.Count > 0 ? companyIds[0] : null;
        var session = tokens.Issue(found.Id, companyId, found.PermissionVersion, rememberMe);
        LogSignedIn(logger, found.Id, companyId);
        return new SignedIn(found.Id, companyId, session);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Sign-in refused")]
    private static partial void LogRefused(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Signed in user {UserId} with active company {CompanyId}")]
    private static partial void LogSignedIn(ILogger logger, Guid userId, Guid? companyId);
}

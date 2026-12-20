using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using Tcms.Http;
using Tcms.Identity.Persistence;
using Tcms.Tenancy.Persistence;

namespace Tcms.Identity;

/// <inheritdoc cref="ISocialIdentityService"/>
/// <remarks>
/// Deliberately narrower than <see cref="FederatedIdentityService"/>: it resolves an existing link or makes one for a
/// signed-in caller, and it <strong>never provisions</strong> — account creation stays with invitations and company-IdP
/// JIT, so a social subject nobody linked is one more cause inside the one refusal.
/// </remarks>
internal sealed partial class SocialIdentityService(
    TcmsDbContext db,
    IAppUserRepository users,
    IIdGenerator ids,
    TimeProvider time,
    ILogger<SocialIdentityService> logger) : ISocialIdentityService
{
    private const string SubjectTaken = "uq_user_social_identity_subject";
    private const string ProviderTaken = "uq_user_social_identity_user";

    public async Task<SocialLoginResolution> ResolveLoginAsync(
        SocialProviderKey provider, SocialClaims? claims, CancellationToken cancellationToken)
    {
        if (claims is null || string.IsNullOrWhiteSpace(claims.Subject))
        {
            return new SocialLoginResolution.Refused();
        }

        if (await BySubjectAsync(provider, claims.Subject, cancellationToken) is not { } linked)
        {
            return RefuseLogin(provider, "no account holds this subject");
        }

        if (await users.FindByIdAsync(linked.UserId, cancellationToken) is not { IsActive: true } user)
        {
            return RefuseLogin(provider, "the linked account may not sign in");
        }

        var now = time.GetUtcNow();
        linked.RecordLogin(now);
        user.RecordLogin(now);
        await db.SaveChangesAsync(cancellationToken);
        return new SocialLoginResolution.Resolved(user.Id);
    }

    /// <summary>Idempotent for the same pair; the unique constraints decide a race, and the loser is refused.</summary>
    public async Task<SocialLinkOutcome> LinkAsync(
        Guid userId, SocialProviderKey provider, SocialClaims claims, CancellationToken cancellationToken)
    {
        if (claims is null || string.IsNullOrWhiteSpace(claims.Subject))
        {
            return new SocialLinkOutcome.Refused();
        }

        if (await BySubjectAsync(provider, claims.Subject, cancellationToken) is { } holder)
        {
            return holder.UserId == userId
                ? new SocialLinkOutcome.Linked()
                : RefuseLink(provider, "the subject belongs to a different account");
        }

        if (await ByUserAsync(provider, userId, cancellationToken) is not null)
        {
            return RefuseLink(provider, "the account already has an identity from this provider");
        }

        var email = string.IsNullOrWhiteSpace(claims.Email) ? null : claims.Email.Trim();
        db.Set<UserSocialIdentity>().Add(UserSocialIdentity.Link(ids.NewId(), userId, provider, claims.Subject, email, time.GetUtcNow()));
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException raced) when (raced.InnerException is PostgresException { ConstraintName: SubjectTaken or ProviderTaken })
        {
            db.ChangeTracker.Clear();
            return RefuseLink(provider, "a concurrent link won the race");
        }

        LogLinked(logger, userId, provider);
        return new SocialLinkOutcome.Linked();
    }

    /// <summary>
    /// Refuses when the identity is the account's only credential. The guard counts the password and the other social
    /// identities and deliberately not company-IdP ones: <c>user_identity</c> is under RLS per company, so a count from
    /// here would be incomplete, and the safe direction is to refuse.
    /// </summary>
    public async Task<SocialUnlinkOutcome> UnlinkAsync(Guid userId, SocialProviderKey provider, CancellationToken cancellationToken)
    {
        if (await ByUserAsync(provider, userId, cancellationToken) is not { } linked)
        {
            return new SocialUnlinkOutcome.Unlinked();
        }

        var user = await users.FindByIdAsync(userId, cancellationToken);
        if (user?.PasswordHash is null
            && await db.Set<UserSocialIdentity>().CountAsync(identity => identity.UserId == userId, cancellationToken) <= 1)
        {
            return new SocialUnlinkOutcome.LastCredential();
        }

        db.Set<UserSocialIdentity>().Remove(linked);
        await db.SaveChangesAsync(cancellationToken);
        LogUnlinked(logger, userId, provider);
        return new SocialUnlinkOutcome.Unlinked();
    }

    public async Task<IReadOnlyList<UserSocialIdentity>> IdentitiesOfAsync(Guid userId, CancellationToken cancellationToken) =>
        await db.Set<UserSocialIdentity>().AsNoTracking()
            .Where(identity => identity.UserId == userId)
            .OrderBy(identity => identity.LinkedAt)
            .ThenBy(identity => identity.Id)
            .ToListAsync(cancellationToken);

    private Task<UserSocialIdentity?> BySubjectAsync(SocialProviderKey provider, string subject, CancellationToken cancellationToken)
    {
        var stored = UserSocialIdentity.StoredName(provider);
        return db.Set<UserSocialIdentity>().SingleOrDefaultAsync(
            identity => identity.Provider == stored && identity.Subject == subject, cancellationToken);
    }

    private Task<UserSocialIdentity?> ByUserAsync(SocialProviderKey provider, Guid userId, CancellationToken cancellationToken)
    {
        var stored = UserSocialIdentity.StoredName(provider);
        return db.Set<UserSocialIdentity>().SingleOrDefaultAsync(
            identity => identity.Provider == stored && identity.UserId == userId, cancellationToken);
    }

    private SocialLoginResolution.Refused RefuseLogin(SocialProviderKey provider, string because)
    {
        LogLoginRefused(logger, provider, because);
        return new SocialLoginResolution.Refused();
    }

    private SocialLinkOutcome.Refused RefuseLink(SocialProviderKey provider, string because)
    {
        LogLinkRefused(logger, provider, because);
        return new SocialLinkOutcome.Refused();
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Social sign-in refused against {Provider}: {Because}")]
    private static partial void LogLoginRefused(ILogger logger, SocialProviderKey provider, string because);

    [LoggerMessage(Level = LogLevel.Information, Message = "Social link refused against {Provider}: {Because}")]
    private static partial void LogLinkRefused(ILogger logger, SocialProviderKey provider, string because);

    [LoggerMessage(Level = LogLevel.Information, Message = "Linked user {UserId} to social provider {Provider}")]
    private static partial void LogLinked(ILogger logger, Guid userId, SocialProviderKey provider);

    [LoggerMessage(Level = LogLevel.Information, Message = "Unlinked user {UserId} from social provider {Provider}")]
    private static partial void LogUnlinked(ILogger logger, Guid userId, SocialProviderKey provider);
}

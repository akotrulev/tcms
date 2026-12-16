using Tcms.Identity.Persistence;

namespace Tcms.Identity;

/// <summary>
/// The social policy layer — resolve, link, unlink; never provision. The Java <c>SocialIdentityService</c>. Every call
/// is instance-level: <c>user_social_identity</c> and <c>app_user</c> carry no company (ERD §0.1), and the callers
/// run before any company is chosen.
/// </summary>
public interface ISocialIdentityService
{
    /// <summary>
    /// The ACTIVE account <paramref name="claims"/>' subject is linked to, stamping <c>last_login_at</c> on the identity
    /// and on the account; <see cref="SocialLoginResolution.Refused"/> otherwise. The email plays no part.
    /// </summary>
    Task<SocialLoginResolution> ResolveLoginAsync(SocialProviderKey provider, SocialClaims? claims, CancellationToken cancellationToken);

    /// <summary>Links the subject to <paramref name="userId"/>, recording the asserted email (trimmed) as provenance.</summary>
    Task<SocialLinkOutcome> LinkAsync(Guid userId, SocialProviderKey provider, SocialClaims claims, CancellationToken cancellationToken);

    /// <summary>Removes <paramref name="userId"/>'s identity from <paramref name="provider"/>, unless it is the last credential.</summary>
    Task<SocialUnlinkOutcome> UnlinkAsync(Guid userId, SocialProviderKey provider, CancellationToken cancellationToken);

    /// <summary><paramref name="userId"/>'s identities, oldest link first.</summary>
    Task<IReadOnlyList<UserSocialIdentity>> IdentitiesOfAsync(Guid userId, CancellationToken cancellationToken);
}

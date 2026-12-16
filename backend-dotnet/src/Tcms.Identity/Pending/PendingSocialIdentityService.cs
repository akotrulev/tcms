using Tcms.Identity.Persistence;

namespace Tcms.Identity.Pending;

/// <summary>Plan 026 Q2's stand-in for B4's social policy layer.</summary>
internal sealed class PendingSocialIdentityService : ISocialIdentityService
{
    public Task<SocialLoginResolution> ResolveLoginAsync(
        SocialProviderKey provider, SocialClaims? claims, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B4");

    public Task<SocialLinkOutcome> LinkAsync(
        Guid userId, SocialProviderKey provider, SocialClaims claims, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B4");

    public Task<SocialUnlinkOutcome> UnlinkAsync(Guid userId, SocialProviderKey provider, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B4");

    public Task<IReadOnlyList<UserSocialIdentity>> IdentitiesOfAsync(Guid userId, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B4");
}

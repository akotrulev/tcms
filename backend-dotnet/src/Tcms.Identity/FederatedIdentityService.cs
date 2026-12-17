using Microsoft.Extensions.Logging;
using Tcms.Http;
using Tcms.Identity.Persistence;

namespace Tcms.Identity;

/// <inheritdoc cref="IFederatedIdentityService"/>
/// <remarks>
/// <para><b>The subject is consulted first, and email not at all when it hits</b>: a person whose address changed at the
/// issuer still resolves to their own account, memberships and authorship. Get the order wrong and a rename forks them.</para>
/// <para><b>Every refusal is the same refusal</b>, its cause logged and never returned: anything finer is an oracle for who
/// has an account here and which client they work for.</para>
/// <para>Issuer trust is company-local by the schema, not by a check here: <c>identity_provider</c> is under RLS, so another
/// company's provider id never reaches this class.</para>
/// </remarks>
internal sealed partial class FederatedIdentityService(
    IFederatedAccounts accounts,
    IAppUserRepository users,
    ICompanyMembershipRepository memberships,
    IIdGenerator ids,
    TimeProvider time,
    ILogger<FederatedIdentityService> logger) : IFederatedIdentityService
{
    public async Task<FederatedResolution> ResolveAsync(
        IdentityProvider provider, FederatedClaims? claims, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(provider);
        if (claims is null || string.IsNullOrWhiteSpace(claims.Subject))
        {
            return new FederatedResolution.Refused();
        }

        var now = time.GetUtcNow();
        if (await accounts.FindLinkedAsync(provider.Id, claims.Subject, cancellationToken) is { } linked)
        {
            return await AdmitAsync(linked, now, cancellationToken);
        }

        if (Normalised(claims.Email) is not { } email)
        {
            return Refuse(provider, "the assertion carried no email address");
        }

        if (await users.FindByEmailAsync(email, cancellationToken) is { } holder)
        {
            return provider.AutoLinkVerifiedEmail && claims.EmailVerified
                ? await LinkAsync(provider, holder, claims.Subject, email, now, cancellationToken)
                : Refuse(provider, "an account holds the address and auto-linking does not apply");
        }

        return provider.JitProvisioning
            ? await ProvisionAsync(provider, claims, claims.Subject, email, now, cancellationToken)
            : Refuse(provider, "no account holds the address and the provider does not provision");
    }

    /// <summary>
    /// Both gates are asked again rather than trusted from link time: an account deactivated, or a membership removed,
    /// stops signing in through the issuer as promptly as it stops signing in locally.
    /// </summary>
    private async Task<FederatedResolution> AdmitAsync(UserIdentity identity, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var user = await users.FindByIdAsync(identity.UserId, cancellationToken);
        if (user is null || !user.IsActive
            || !await memberships.IsActiveMemberAsync(identity.CompanyId, identity.UserId, cancellationToken))
        {
            LogInadmissible(logger, identity.ProviderId);
            return new FederatedResolution.Refused();
        }

        identity.RecordLogin(now);
        user.RecordLogin(now);
        await accounts.SaveAsync(cancellationToken);
        return new FederatedResolution.Resolved(user.Id, Provisioned: false);
    }

    private async Task<FederatedResolution> LinkAsync(
        IdentityProvider provider, AppUser user, string subject, string email, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (!user.IsActive || !await memberships.IsActiveMemberAsync(provider.CompanyId, user.Id, cancellationToken))
        {
            return Refuse(provider, "the account holding the address may not sign in here");
        }

        user.RecordLogin(now);
        await accounts.LinkAsync(UserIdentity.Link(ids.NewId(), provider.CompanyId, user.Id, provider.Id, subject, email, now), cancellationToken);
        LogLinked(logger, user.Id, provider.Id);
        return new FederatedResolution.Resolved(user.Id, Provisioned: false);
    }

    /// <summary>
    /// Just in time — <strong>exactly what accepting an invitation produces</strong>: an account, an ACTIVE membership and
    /// the <c>company:read</c> baseline, and no role of any kind, so SSO is never a side door to more than the invitation
    /// grants (roles spec §A7).
    /// </summary>
    private async Task<FederatedResolution> ProvisionAsync(
        IdentityProvider provider, FederatedClaims claims, string subject, string email, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var displayName = Normalised(claims.Name) ?? email;
        var user = AppUser.Federate(ids.NewId(), email, displayName, now);
        user.RecordLogin(now);
        var membership = CompanyMembership.Invite(provider.CompanyId, user.Id, displayName, invitedBy: null, now);
        membership.Accept(now);
        var identity = UserIdentity.Link(ids.NewId(), provider.CompanyId, user.Id, provider.Id, subject, email, now);
        await accounts.ProvisionAsync(user, membership, identity, cancellationToken);
        LogProvisioned(logger, user.Id, provider.Id);
        return new FederatedResolution.Resolved(user.Id, Provisioned: true);
    }

    private FederatedResolution.Refused Refuse(IdentityProvider provider, string because)
    {
        LogRefused(logger, provider.Id, because);
        return new FederatedResolution.Refused();
    }

    private static string? Normalised(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    [LoggerMessage(Level = LogLevel.Information, Message = "Federated sign-in refused for a linked identity at provider {ProviderId} that is no longer admissible")]
    private static partial void LogInadmissible(ILogger logger, Guid providerId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Linked user {UserId} to provider {ProviderId} on a verified address")]
    private static partial void LogLinked(ILogger logger, Guid userId, Guid providerId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Provisioned user {UserId} from provider {ProviderId}")]
    private static partial void LogProvisioned(ILogger logger, Guid userId, Guid providerId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Federated sign-in refused against provider {ProviderId}: {Because}")]
    private static partial void LogRefused(ILogger logger, Guid providerId, string because);
}

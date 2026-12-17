using Tcms.Identity.Persistence;

namespace Tcms.Identity;

/// <summary>
/// What a verified external assertion may become here — link, provision, or refuse. The Java
/// <c>FederatedIdentityService</c>: pure policy over the database, with no network (the protocol half is <c>Tcms.Auth</c>'s).
/// </summary>
public interface IFederatedIdentityService
{
    /// <summary>
    /// Resolves the assertion to the account that will hold the session. <strong>Must run with
    /// <paramref name="provider"/>'s company open</strong>: every table below is company-owned, so any other scope refuses
    /// everybody. In order, and the order is the policy: an already-linked subject (email never read); an existing account
    /// on a verified address when the provider auto-links; a new account when it provisions just in time; else refused.
    /// </summary>
    Task<FederatedResolution> ResolveAsync(IdentityProvider provider, FederatedClaims? claims, CancellationToken cancellationToken);
}

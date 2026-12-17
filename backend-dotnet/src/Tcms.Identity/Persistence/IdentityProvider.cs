using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in IdentityProvider.Behaviour.cs.
namespace Tcms.Identity.Persistence;

/// <summary>
/// One external issuer a company authenticates its own people against (plan §6r). Company-owned and FORCE RLS-protected: issuer trust is COMPANY-LOCAL, so a different client&apos;s IdP asserting a subject can never resolve to this company&apos;s user. Provider RESOLUTION before a session exists goes through tcms_resolve_identity_provider, not through this table directly.
/// </summary>
public sealed partial class IdentityProvider : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private IdentityProvider()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public string Key { get; private set; }

    public string Kind { get; private set; }

    public string DisplayName { get; private set; }

    /// <summary>
    /// Where the authority lives, and what it means follows `kind`. OIDC: the issuer, always https, because the discovery document -- and therefore the signing-key URL every assertion is checked against -- is read from it. LDAP: the directory URL, ldaps:// or ldap:// with start_tls -- a plain bind puts the PERSON&apos;S OWN directory password on the wire, which is a larger exposure than the https gate covers, and there is deliberately no flag that permits it.
    /// </summary>
    public string IssuerUri { get; private set; }

    public string? ClientId { get; private set; }

    /// <summary>
    /// ENCRYPTED, not hashed -- unlike every other credential in this schema. A token exchange needs the plaintext back, so InvitationTokens&apos;/api_token_lookup&apos;s SHA-256 digest is the wrong tool here and reusing it would make the secret unusable. Never in a response, log, audit event or error message (§6r). Nullable: a public client uses PKCE alone.
    /// </summary>
    public byte[]? ClientSecretEncrypted { get; private set; }

    /// <summary>
    /// Defaults FALSE (#38): an IdP authoritative for one organisation is not authoritative for who may enter a client&apos;s company. First login with no invitation is refused unless this is on.
    /// </summary>
    public bool JitProvisioning { get; private set; }

    public bool AutoLinkVerifiedEmail { get; private set; }

    public string? GroupClaim { get; private set; }

    /// <summary>
    /// Defaults FALSE so a half-configured provider is never a live sign-in route. Read AFTER the company context is open, so a disabled provider refuses on the same code path as every other refusal and is indistinguishable from them (§6r).
    /// </summary>
    public bool Enabled { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public long LockVersion { get; private set; }

    public string? BindDn { get; private set; }

    /// <summary>
    /// ENCRYPTED, not hashed, for client_secret_encrypted&apos;s reason: a bind PRESENTS it. Never in a response, log, audit event or error message. Null means an anonymous search, which some directories permit and Active Directory does not.
    /// </summary>
    public byte[]? BindPasswordEncrypted { get; private set; }

    public bool StartTls { get; private set; }

    public string? UserSearchBase { get; private set; }

    /// <summary>
    /// Must contain {0}, which is where the typed address is substituted WITH RFC 4515 ESCAPING APPLIED. Concatenating it instead is LDAP filter injection on an unauthenticated surface, whose best case is matching the wrong person. IdentityProviderService refuses a filter without the placeholder.
    /// </summary>
    public string? UserSearchFilter { get; private set; }

    /// <summary>
    /// The directory&apos;s immutable identifier -- objectGUID on AD, entryUUID on OpenLDAP -- and it is what lands in user_identity.subject. NEVER a DN: a DN encodes tree position, so moving somebody between OUs would orphan their account, their memberships and their authorship.
    /// </summary>
    public string? UserIdAttribute { get; private set; }

    public string? EmailAttribute { get; private set; }

    public string? DisplayNameAttribute { get; private set; }
}

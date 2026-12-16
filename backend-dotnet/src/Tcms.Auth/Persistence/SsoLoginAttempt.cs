// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in SsoLoginAttempt.Behaviour.cs.
namespace Tcms.Auth.Persistence;

/// <summary>
/// Instance-level, NO RLS (ERD §0.1 exception list, decided here). Answers exactly one question -- which in-flight authorization request is this callback -- because it is asked before any company context can exist. company_id is a TARGET, the company the attempt is against, not a tenancy discriminator. Holds NOTHING identifying: no email, no subject, no user id, because at insert time none of them are known yet. Rows are single-use and short-lived, so the table is empty in steady state.
/// </summary>
public sealed partial class SsoLoginAttempt
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private SsoLoginAttempt()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ProviderId { get; private set; }

    public string StateHash { get; private set; }

    /// <summary>
    /// The PKCE verifier, held server-side. The rejected alternative was a signed cookie, which puts a confidential client&apos;s PKCE secret in the browser.
    /// </summary>
    public string CodeVerifier { get; private set; }

    public string Nonce { get; private set; }

    public string RedirectUri { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime ExpiresAt { get; private set; }

    /// <summary>
    /// Single-use. Stamped BEFORE the token exchange, not after: stamping it after leaves a window in which two concurrent callbacks carrying the same `state` both pass the check.
    /// </summary>
    public DateTime? ConsumedAt { get; private set; }
}

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in SocialLoginAttempt.Behaviour.cs.
namespace Tcms.Auth.Persistence;

/// <summary>
/// Instance-level (ERD §0.1): consulted before any session exists, like sso_login_attempt. state_hash is the single-use binding; consumed_at is the anti-replay claim.
/// </summary>
public sealed partial class SocialLoginAttempt
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private SocialLoginAttempt()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public string Provider { get; private set; }

    public string Intent { get; private set; }

    public Guid? UserId { get; private set; }

    public string StateHash { get; private set; }

    public string CodeVerifier { get; private set; }

    public string Nonce { get; private set; }

    public string RedirectUri { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime ExpiresAt { get; private set; }

    public DateTime? ConsumedAt { get; private set; }
}

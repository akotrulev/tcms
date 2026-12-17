// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in MembershipInvitation.Behaviour.cs.
namespace Tcms.Identity.Persistence;

/// <summary>
/// INSTANCE-LEVEL by decision (ERD §0.1): the accept path runs before authentication, so no company context can exist when the token is looked up, and CompanyContext is never populated from request input. Carries no email or name — every human-readable fact stays in app_user and company_membership. See the V6 header for the full reasoning and its cost.
/// </summary>
public sealed partial class MembershipInvitation
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private MembershipInvitation()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid UserId { get; private set; }

    /// <summary>
    /// Hex SHA-256 of the secret. The plaintext is returned to the issuer exactly once and never stored, so a read of this table yields nothing redeemable. Unsalted deliberately: the secret is 32 CSPRNG bytes, so there is no dictionary and a slow KDF would only add latency to an equality lookup.
    /// </summary>
    public string TokenHash { get; private set; }

    public DateTime ExpiresAt { get; private set; }

    public DateTime? ConsumedAt { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public long LockVersion { get; private set; }
}

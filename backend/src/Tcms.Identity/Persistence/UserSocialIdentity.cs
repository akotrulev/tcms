// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in UserSocialIdentity.Behaviour.cs.
namespace Tcms.Identity.Persistence;

/// <summary>
/// Instance-level (ERD §0.1): a person&apos;s social identity spans their companies. The key is (provider, subject), NEVER email — §6r&apos;s rule, same reason as user_identity.
/// </summary>
public sealed partial class UserSocialIdentity
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private UserSocialIdentity()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public string Provider { get; private set; }

    public string Subject { get; private set; }

    /// <summary>
    /// What the provider asserted when the link was made. Provenance only; never read as a key.
    /// </summary>
    public string? EmailAtLink { get; private set; }

    public DateTime LinkedAt { get; private set; }

    public DateTime? LastLoginAt { get; private set; }
}

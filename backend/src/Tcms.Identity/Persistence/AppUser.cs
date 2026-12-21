// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in AppUser.Behaviour.cs.
namespace Tcms.Identity.Persistence;

public sealed partial class AppUser
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private AppUser()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public string Email { get; private set; }

    /// <summary>
    /// For the Instance Admin directory only. Every user-facing rendering site resolves the name through the ACTIVE company&apos;s membership (§6u).
    /// </summary>
    public string CanonicalName { get; private set; }

    /// <summary>
    /// Nullable so SSO-only users are possible in M4 without a schema change. The break-glass Instance Admin must always have one (plan §6r).
    /// </summary>
    public string? PasswordHash { get; private set; }

    /// <summary>
    /// Users are never hard-deleted; DEACTIVATED preserves authorship in versions and audit. An IdP-removed user is deactivated, never deleted.
    /// </summary>
    public string Status { get; private set; }

    public string Locale { get; private set; }

    public string Timezone { get; private set; }

    public DateTime? LastLoginAt { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public long LockVersion { get; private set; }

    /// <summary>
    /// The `pv` revocation epoch (plan §6b). Bumped on any change to this user&apos;s effective authorization — role assignment, team membership, company membership, account status. A session token carries the value it was issued with; a mismatch on any request means the token predates a revocation and re-authentication is required. Mandatory, not an optimization: without it a revoked grant survives until the token expires.
    /// </summary>
    public int PermissionVersion { get; private set; }

    /// <summary>
    /// SERVER_AGENT marks the one seeded row AI work is attributed to when no person ran it. It cannot sign in (no password), be invited or be granted anything.
    /// </summary>
    public string Kind { get; private set; }
}

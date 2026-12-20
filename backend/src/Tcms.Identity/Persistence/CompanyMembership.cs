using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in CompanyMembership.Behaviour.cs.
namespace Tcms.Identity.Persistence;

/// <summary>
/// Membership is a PRECONDITION for every permission, not a source of any (plan §6b). A non-member resolves to the empty permission set regardless of stale grants, so offboarding is one row update. The one place the permission model is not a pure union — deliberately.
/// </summary>
public sealed partial class CompanyMembership : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private CompanyMembership()
    {
    }
#pragma warning restore CS8618

    public Guid CompanyId { get; private set; }

    public Guid UserId { get; private set; }

    /// <summary>
    /// PER-MEMBERSHIP, not global (§6u): a contractor may be &quot;A. Kotrulev&quot; in one client and &quot;Aleks (Vendor)&quot; in another, and neither client can see or overwrite the other&apos;s.
    /// </summary>
    public string DisplayName { get; private set; }

    public string? AvatarUrl { get; private set; }

    /// <summary>
    /// Accepting an invitation grants the Company Member baseline with no project access — the same default as SSO JIT provisioning, so SSO cannot be a side door to more capability than the invite flow grants.
    /// </summary>
    public string Status { get; private set; }

    public Guid? InvitedBy { get; private set; }

    public DateTime InvitedAt { get; private set; }

    public DateTime? AcceptedAt { get; private set; }

    public long LockVersion { get; private set; }
}

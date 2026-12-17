using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in UserIdentity.Behaviour.cs.
namespace Tcms.Identity.Persistence;

/// <summary>
/// One external identity bound to one TCMS user. The key is (provider, subject) and NEVER the email: emails change and get reassigned, and the IdP `sub` is the only stable handle (§6r). An already-linked subject resolves without email being consulted at all -- otherwise a user whose corporate address changed loses their account and their authorship.
/// </summary>
public sealed partial class UserIdentity : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private UserIdentity()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid UserId { get; private set; }

    public Guid ProviderId { get; private set; }

    public string Subject { get; private set; }

    /// <summary>
    /// What the IdP said at link time, kept as a record. NEVER read back as a key.
    /// </summary>
    public string? EmailAtLink { get; private set; }

    public DateTime LinkedAt { get; private set; }

    public DateTime? LastLoginAt { get; private set; }
}

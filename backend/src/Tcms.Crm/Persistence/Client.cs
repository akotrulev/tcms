using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in Client.Behaviour.cs.
namespace Tcms.Crm.Persistence;

/// <summary>
/// A company&apos;s own customer -- an ATTRIBUTE of a project, never a level of the hierarchy (scope D1). It carries no isolation semantics and no permission scope: the two gates stay company filter then project grant, and a client is visible iff you hold client:read at company scope or you can see a project that references it. NO rate, cost or invoice column here or on any table this module owns -- that is M8.
/// </summary>
public sealed partial class Client : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private Client()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public string Name { get; private set; }

    public string? Location { get; private set; }

    public string? Industry { get; private set; }

    public string? Notes { get; private set; }

    /// <summary>
    /// ARCHIVED hides the client from the default list and from the project picker -- except on a project already attached to it, which keeps naming it. This is what DELETE points at when a project references the client (018 D-k).
    /// </summary>
    public string Status { get; private set; }

    /// <summary>
    /// Nullable, and null is the default rather than a gap -- client-new.html opens on &quot;-- nobody yet --&quot;. SET NULL on the person&apos;s deletion, so a leaver cannot pin the record.
    /// </summary>
    public Guid? AccountManagerId { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public long LockVersion { get; private set; }
}

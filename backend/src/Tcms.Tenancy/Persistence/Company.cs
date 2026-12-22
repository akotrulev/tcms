// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in Company.Behaviour.cs.
namespace Tcms.Tenancy.Persistence;

/// <summary>
/// A separate CLIENT organisation — the top-level isolation boundary (plan §6s). Provisioned by the provision-company operator script, never through an admin UI. NOT under RLS: the Instance Admin reads it to resolve a slug before any company context exists.
/// </summary>
public sealed partial class Company
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private Company()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    /// <summary>
    /// Immutable after provisioning: it appears in every URL (/c/{slug}, /{slug}/login) and shared link.
    /// </summary>
    public string Slug { get; private set; }

    public string DisplayName { get; private set; }

    /// <summary>
    /// SUSPENDED must be HONORED IN CODE: refuse all non-Instance-Admin access, return 503 from ingestion with a reason, leave data untouched. Default lifecycle policy is suspend, never delete. There is deliberately no ARCHIVED state.
    /// </summary>
    public string Status { get; private set; }

    public string? LogoStorageKey { get; private set; }

    /// <summary>
    /// Two brand colours only (§6u). The MUI theme is DERIVED from them with contrast-safe foregrounds computed and validated at save time — WCAG AA on execution screens is a commitment a client-chosen accent would otherwise break silently. Status colours are NOT brandable.
    /// </summary>
    public string? BrandPrimaryColor { get; private set; }

    public string? BrandAccentColor { get; private set; }

    public string? FaviconEmoji { get; private set; }

    public long? StorageQuotaBytes { get; private set; }

    public string Settings { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public long LockVersion { get; private set; }

    /// <summary>
    /// Whether the company has the Time module: timesheets, approvals and hours logged on issues.
    /// </summary>
    public bool TimeEnabled { get; private set; }

    /// <summary>
    /// Whether the company has the Staffing module: directory, capacity, allocations and absences.
    /// </summary>
    public bool StaffingEnabled { get; private set; }

    /// <summary>
    /// Whether the company has the Clients module: client companies, their contacts and a project&apos;s client.
    /// </summary>
    public bool ClientsEnabled { get; private set; }

    /// <summary>
    /// Whether the company has the Billing module: rate cards, budgets and invoices. Needs Time and Clients.
    /// </summary>
    public bool BillingEnabled { get; private set; }
}

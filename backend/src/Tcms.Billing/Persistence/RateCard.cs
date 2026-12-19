using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in RateCard.Behaviour.cs.
namespace Tcms.Billing.Persistence;

/// <summary>
/// ONE PER CLIENT (019 D-d). The currency lives HERE and not on the invoice, which is what makes an invoice&apos;s currency a property of its client rather than a field on a form -- and what makes a cross-client invoice structurally impossible rather than merely refused. billing.html carries a EUR client and a CHF client two rows apart, which is why the company totals on /billing/summary are ARRAYS of {amount, currency} (019 D-l).
/// </summary>
public sealed partial class RateCard : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private RateCard()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    /// <summary>
    /// NOT NULL, so an internal project -- project.client_id is nullable forever and there is no synthetic &quot;Internal&quot; client (scope D1 rule 1) -- can never be priced. That is the intended shape: billing.html draws Internal Platform with no client, no budget and 126 approved hours, in the same table as three billed projects, with no warning tone (019 D-p). CASCADE from client: a card prices one organisation&apos;s work and an organisation this company no longer records has no work to price, exactly as client_contact cascades one table over.
    /// </summary>
    public Guid ClientId { get; private set; }

    public string Currency { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public long LockVersion { get; private set; }
}

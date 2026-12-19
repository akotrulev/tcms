using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in RateCardEntry.Behaviour.cs.
namespace Tcms.Billing.Persistence;

/// <summary>
/// THE EFFECTIVE DATE IS HERE AND NOT ON THE CARD: billing.html&apos;s Acme rows read &quot;from 1 Jan 2026&quot; for two roles and &quot;from 1 Jul 2026&quot; for one person. The rate for an hour is the most specific entry effective on or before that hour&apos;s spent_on -- PERSON, then ROLE, then ALL_ROLES -- and where two ROLE entries match, the HIGHER wins (019 D-d). ck_rate_card_entry_shape is the same device as ck_time_entry_subject_shape one migration over: a shape the database holds is one the application cannot drift from.
/// </summary>
public sealed partial class RateCardEntry : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private RateCardEntry()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid RateCardId { get; private set; }

    /// <summary>
    /// PERSON beats ROLE beats ALL_ROLES, and a ROLE entry matches only a role the person actually holds ON THAT PROJECT (019 D-d). Where two ROLE entries both match, the HIGHER rate wins -- deterministic by construction and a decision rather than a coin toss: refusing the hour as ambiguous would turn a rate-card configuration a Finance user could not have anticipated into hours that silently fail to bill.
    /// </summary>
    public string Scope { get; private set; }

    public Guid? PersonId { get; private set; }

    /// <summary>
    /// Points at `role`, which is INSTANCE-LEVEL and on ERD §0.1&apos;s exception list -- the seven built-ins carry no company_id. The isolation lives on THIS row, which carries company_id and its own FORCE policy; what is shared is only the name of a role every company already sees.
    /// </summary>
    public Guid? RoleId { get; private set; }

    public decimal HourlyRate { get; private set; }

    /// <summary>
    /// Effective ON OR BEFORE the hour&apos;s spent_on -- as of the DAY WORKED, never the day invoiced. An entry added in July does not reprice June, and that is the same promise invoice_line.rate_applied keeps one step further downstream.
    /// </summary>
    public DateOnly EffectiveFrom { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }
}

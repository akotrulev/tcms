using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in CardAnnotation.Behaviour.cs.
namespace Tcms.Work.Persistence;

/// <summary>
/// Personal metadata on a DERIVED card without owning its status — satisfies &quot;let me note something on that execution card&quot; without breaking the invariant (plan §6l).
/// </summary>
public sealed partial class CardAnnotation : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private CardAnnotation()
    {
    }
#pragma warning restore CS8618

    public Guid CompanyId { get; private set; }

    public Guid UserId { get; private set; }

    public string SourceType { get; private set; }

    public Guid SourceId { get; private set; }

    public string? Note { get; private set; }

    public DateOnly? PersonalDueDate { get; private set; }

    public bool Flagged { get; private set; }
}

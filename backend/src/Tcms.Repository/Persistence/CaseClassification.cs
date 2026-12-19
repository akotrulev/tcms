using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in CaseClassification.Behaviour.cs.
namespace Tcms.Repository.Persistence;

public sealed partial class CaseClassification : ICompanyOwned
{
    private CaseClassification()
    {
    }

    public Guid CompanyId { get; private set; }

    public Guid CaseId { get; private set; }

    public Guid ValueId { get; private set; }

    /// <summary>
    /// Denormalized so SINGLE-cardinality dimensions can be enforced by trigger (the predicate depends on classification_dimension, so a plain unique index will not do).
    /// </summary>
    public Guid DimensionId { get; private set; }
}

using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in IssueLabel.Behaviour.cs.
namespace Tcms.Tracker.Persistence;

/// <summary>
/// The informal, fast-moving axis, and DELIBERATELY NOT a taxonomy — classification_dimension and case_tag are what this schema has for controlled vocabulary. A label is project-scoped, needs no dimension, and is deleted without a migration plan.
/// </summary>
public sealed partial class IssueLabel : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private IssueLabel()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ProjectId { get; private set; }

    public string Name { get; private set; }

    /// <summary>
    /// A DESIGN-TOKEN NAME, never a hex value. Label and status colour is data the palette owns, and a stored value would be invisible in the other colour scheme because this product swaps the whole palette on the document&apos;s colour-scheme attribute. The column is named for the wire property, which lost its longer name to the check that refuses any response property spelling a credential.
    /// </summary>
    public string Color { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }
}

using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in ImportDroppedField.Behaviour.cs.
namespace Tcms.Tracker.Persistence;

/// <summary>
/// D15&apos;s report, one row per field type the import did not bring across. ROWS AND NOT A RENDERED STRING: a year on, the question is &quot;how many Story Points values did we drop across every import&quot;, and a paragraph cannot answer it. THE SAME LIST THE PREVIEW SHOWED — one derivation in tracker/imports/DroppedFields.java feeds both, and ImportReportMatchesPreviewTest asserts the two responses are equal element for element.
/// </summary>
public sealed partial class ImportDroppedField : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private ImportDroppedField()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ImportRunId { get; private set; }

    public string FieldName { get; private set; }

    public string FieldType { get; private set; }

    public int ValueCount { get; private set; }

    /// <summary>
    /// Why, in the words the preview used, STORED rather than looked up at read time. The sentence is part of what was said at the time, so editing the catalogue must not retroactively rewrite a report — the argument issue.issue_key&apos;s comment makes about composed keys.
    /// </summary>
    public string Reason { get; private set; }

    public int Position { get; private set; }
}

using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in TestCaseDraft.Behaviour.cs.
namespace Tcms.Repository.Persistence;

/// <summary>
/// Autosave buffer, ONE ROW PER PERSON PER CASE since V64 (audit D1). NEVER versioned. An explicit save promotes the saver&apos;s buffer into test_case + a new test_case_version and clears THAT ROW — this is what keeps history free of keystroke noise (plan §6j). A colleague&apos;s save no longer clears your draft; it makes it stale, which CaseDraft.stale reports and the editor shows without refusing to restore.
/// </summary>
public sealed partial class TestCaseDraft : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private TestCaseDraft()
    {
    }
#pragma warning restore CS8618

    public Guid CaseId { get; private set; }

    public Guid CompanyId { get; private set; }

    public string Content { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    /// <summary>
    /// Whose buffer this is, and half the primary key — not an audit stamp. Was updated_by, nullable, when the row was keyed on the case alone (V1 → V63) and the wire had to disclose that the draft on offer might be somebody else&apos;s.
    /// </summary>
    public Guid UserId { get; private set; }
}

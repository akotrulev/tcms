using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in RunbookRevision.Behaviour.cs.
namespace Tcms.Tracker.Persistence;

/// <summary>
/// One saved text of a runbook&apos;s notes or of one of its tests (plan 045). A row is added, never edited.
/// </summary>
public sealed partial class RunbookRevision : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private RunbookRevision()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid RunbookId { get; private set; }

    /// <summary>
    /// The test the text is of, or NULL for the notes.
    /// </summary>
    public Guid? TestId { get; private set; }

    public string? Title { get; private set; }

    public string Body { get; private set; }

    /// <summary>
    /// The conditions of issues the test carries out, an array of {issueId, checkId, checkText}.
    /// </summary>
    public string Carries { get; private set; }

    /// <summary>
    /// The keys of the test cases the test carries out, shown as links.
    /// </summary>
    public string CaseKeys { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public Guid CreatedBy { get; private set; }

    /// <summary>
    /// Written by an assistant or a script rather than in a signed-in session.
    /// </summary>
    public bool ByToken { get; private set; }
}

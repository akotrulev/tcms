using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in RunbookRunIssue.Behaviour.cs.
namespace Tcms.Tracker.Persistence;

/// <summary>
/// What one finished run found for one issue (plan 045). Written when the run is finished.
/// </summary>
public sealed partial class RunbookRunIssue : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private RunbookRunIssue()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid RunId { get; private set; }

    public Guid IssueId { get; private set; }

    public string Result { get; private set; }

    public string? Checked { get; private set; }

    public string? Note { get; private set; }

    /// <summary>
    /// Why it was held for a person when the run finished, or NULL when it was not.
    /// </summary>
    public string? Waiting { get; private set; }

    /// <summary>
    /// The release_check the run recorded for the issue, or NULL when it recorded none.
    /// </summary>
    public Guid? CheckId { get; private set; }

    /// <summary>
    /// The check lines and test keys not run of a NOT_TESTED outcome, as they were when the run finished.
    /// </summary>
    public string NotRun { get; private set; }
}

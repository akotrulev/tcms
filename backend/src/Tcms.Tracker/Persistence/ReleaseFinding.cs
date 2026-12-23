using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in ReleaseFinding.Behaviour.cs.
namespace Tcms.Tracker.Persistence;

/// <summary>
/// One thing a run found in a cut release, kept as a report until a person logs or closes it (plan 046). Not an issue.
/// </summary>
public sealed partial class ReleaseFinding : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private ReleaseFinding()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ProjectId { get; private set; }

    public Guid ReleaseId { get; private set; }

    public Guid RunId { get; private set; }

    /// <summary>
    /// The test whose result in this run the finding cites, or NULL.
    /// </summary>
    public Guid? TestId { get; private set; }

    /// <summary>
    /// The finding&apos;s number in its release, from 1.
    /// </summary>
    public int Number { get; private set; }

    /// <summary>
    /// BUG when something written decides what was expected, QUESTION when nothing does.
    /// </summary>
    public string Kind { get; private set; }

    public string Severity { get; private set; }

    public string Title { get; private set; }

    public string? Steps { get; private set; }

    public string? Expected { get; private set; }

    /// <summary>
    /// The criterion, comment, page or ruling that decides the expected result.
    /// </summary>
    public string? DecidedBy { get; private set; }

    public string? Actual { get; private set; }

    public string? Environment { get; private set; }

    public string? Build { get; private set; }

    /// <summary>
    /// The test user and record ids, or that there was no sign-in. Never a password, PIN or secret.
    /// </summary>
    public string? Account { get; private set; }

    /// <summary>
    /// Why there is no evidence file.
    /// </summary>
    public string? NoFileReason { get; private set; }

    /// <summary>
    /// The issue of the release whose test found it, or NULL.
    /// </summary>
    public Guid? FoundInIssueId { get; private set; }

    /// <summary>
    /// The reporter says the found-in bug&apos;s own expected result still fails.
    /// </summary>
    public bool StillFails { get; private set; }

    /// <summary>
    /// The stack the fix lies on, or NULL when the reporter is not sure.
    /// </summary>
    public Guid? StackId { get; private set; }

    /// <summary>
    /// An issue the reporter thinks already describes it.
    /// </summary>
    public Guid? SameAsIssueId { get; private set; }

    public Guid? OwnerId { get; private set; }

    /// <summary>
    /// OPEN (to verify), LOGGED or CLOSED.
    /// </summary>
    public string Status { get; private set; }

    /// <summary>
    /// What logging made of it: NEW_BUG, RETURNED or EXISTING.
    /// </summary>
    public string? Outcome { get; private set; }

    /// <summary>
    /// The issue it became or was added to.
    /// </summary>
    public Guid? IssueId { get; private set; }

    public Guid? VerifiedBy { get; private set; }

    public DateTime? VerifiedAt { get; private set; }

    /// <summary>
    /// Who ruled a question a bug, or NULL.
    /// </summary>
    public Guid? RuledBy { get; private set; }

    public DateTime? RuledAt { get; private set; }

    public string? CloseReason { get; private set; }

    public string? CloseNote { get; private set; }

    public Guid? DuplicateOfId { get; private set; }

    public Guid? ClosedBy { get; private set; }

    public DateTime? ClosedAt { get; private set; }

    /// <summary>
    /// The number every change raises, checked before a change is made.
    /// </summary>
    public int RowVersion { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public Guid CreatedBy { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    /// <summary>
    /// Recorded by an assistant or a script rather than in a signed-in session.
    /// </summary>
    public bool ByToken { get; private set; }

    public string? CreatedIdempotencyKey { get; private set; }
}

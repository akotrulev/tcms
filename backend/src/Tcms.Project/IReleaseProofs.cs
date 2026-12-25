namespace Tcms.Project;

/// <summary>
/// What is proven on each project's open releases, asked by the modules that may not see <c>tracker</c>'s rows (plan 051 D10):
/// declared here and implemented by <c>Tcms.Tracker</c>. Asked in the scope's company. It resolves and does not authorize: the
/// caller passes only projects its reader may read.
/// </summary>
public interface IReleaseProofs
{
    /// <summary>The open releases of <paramref name="projectIds"/>, each with a proof row per counted issue.</summary>
    Task<IReadOnlyList<OpenReleaseProof>> ForOpenReleasesAsync(IReadOnlyCollection<Guid> projectIds, CancellationToken cancellationToken);
}

/// <summary>One open release of a stack and the proof of its counted issues.</summary>
public sealed record OpenReleaseProof(
    Guid ProjectId,
    Guid ReleaseId,
    string StackName,
    string Version,
    DateOnly? TargetDate,
    IReadOnlyList<IssueProof> Issues);

/// <summary>One counted issue of an open release: how far its linked cases prove it.</summary>
/// <param name="DoneAt">
/// When the issue last entered a done status: for one done now, when it entered the status it is in; for one reopened since,
/// the last time it became done before that. Its first done instant when its history names no such move. Null for an issue
/// never done.
/// </param>
public sealed record IssueProof(
    string IssueKey,
    string Title,
    Guid? AssigneeId,
    bool Built,
    ProofStateOf State,
    int CasesToRun,
    int CasesFailed,
    int? EstimatedSec,
    Guid? OpenRunId,
    DateTimeOffset? DoneAt,
    DateTimeOffset? FailedAt,
    IReadOnlyList<Guid> RanBy);

/// <summary>An issue's proof state.</summary>
public enum ProofStateOf
{
    NoCases,
    ToTest,
    Failing,
    Proven,
}

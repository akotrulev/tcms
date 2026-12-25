using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Issues;
using Tcms.Tracker.Releases.Cases;
using ReleaseRow = Tcms.Tracker.Persistence.Release;
using StackRow = Tcms.Tracker.Persistence.Stack;

namespace Tcms.Tracker.Releases.Proof;

/// <summary>
/// The proof of the open releases, for the modules that may not see this one's rows (plan 051 D10): the same read as
/// <c>getReleaseProof</c>. It resolves and does not authorize.
/// </summary>
internal sealed class ReleaseProofs(TcmsDbContext db, ReleaseProofService proofs) : IReleaseProofs
{
    public async Task<IReadOnlyList<OpenReleaseProof>> ForOpenReleasesAsync(
        IReadOnlyCollection<Guid> projectIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(projectIds);
        var wanted = projectIds.ToArray();
        var open = await (
                from release in db.Set<ReleaseRow>().AsNoTracking()
                join stack in db.Set<StackRow>().AsNoTracking() on release.StackId equals stack.Id
                where wanted.Contains(release.ProjectId) && release.Status == nameof(ReleaseStatus.OPEN)
                orderby release.ProjectId, stack.Position, release.Id
                select new { Release = release, StackName = stack.Name })
            .ToListAsync(cancellationToken);
        var proven = new List<ProvenRelease>(open.Count);
        foreach (var found in open)
        {
            proven.Add(await proofs.ProveAsync(found.Release, found.StackName, cancellationToken));
        }

        var movesIntoDone = await MovesIntoDoneAsync(proven.SelectMany(release => release.Issues), cancellationToken);
        return open.Zip(proven, (found, release) => new OpenReleaseProof(
                found.Release.ProjectId,
                found.Release.Id,
                found.StackName,
                found.Release.Version,
                found.Release.TargetDate,
                release.Issues.Select(issue => RowOf(issue, release.Runs, movesIntoDone[issue.Issue.Id])).ToList()))
            .ToList();
    }

    /// <summary>
    /// When the history says each reopened issue moved into a done status, read once for all of them. The history names a
    /// status, so it is matched to the project's status of that name.
    /// </summary>
    private async Task<ILookup<Guid, DateTime>> MovesIntoDoneAsync(
        IEnumerable<ProvenIssue> issues, CancellationToken cancellationToken)
    {
        var reopened = issues
            .Where(issue => issue.Row.StatusKind() != IssueStatusKind.DONE && issue.Issue.DoneAt is not null)
            .Select(issue => issue.Issue.Id)
            .ToArray();
        if (reopened.Length == 0)
        {
            return Array.Empty<MoveIntoDone>().ToLookup(move => move.IssueId, move => move.At);
        }

        var moves = await db.Database.SqlQuery<MoveIntoDone>(
            $"""
            SELECT a.target_ids[1] AS "IssueId", a.occurred_at AS "At"
              FROM audit_event a
              JOIN issue_status s ON s.project_id = a.project_id AND s.name = a.changes->>'to' AND s.kind = 'DONE'
             WHERE a.target_type = 'issue'
               AND a.action = 'issue.moved'
               AND a.target_ids && {reopened}
            """).ToListAsync(cancellationToken);
        return moves.ToLookup(move => move.IssueId, move => move.At);
    }

    private static IssueProof RowOf(ProvenIssue issue, IReadOnlyList<UnfinishedRun> runs, IEnumerable<DateTime> movesIntoDone)
    {
        var toRun = issue.Cases.Where(item => ProofRules.IsToRun(item.Outcome)).ToList();
        var failed = issue.Cases.Where(item => item.Outcome == ReleaseCaseOutcome.FAILED).ToList();
        return new IssueProof(
            issue.Row.Key,
            issue.Issue.Summary ?? issue.Row.Title,
            issue.Issue.AssigneeId,
            issue.Built,
            StateOf(issue.State),
            toRun.Count,
            failed.Count,
            ProofRules.EstimatedSecOf(toRun.Select(item => item.Case.EstimatedDurationSec).ToList()),
            issue.OpenRunAmong(runs)?.RunId,
            DoneAtOf(issue, movesIntoDone),
            failed.Count == 0 ? null : Instant.Of(failed.Max(item => item.Result!.ExecutedAt)),
            RanBy(issue));
    }

    /// <summary>
    /// When the issue last entered a done status (<see cref="ProofRules.LastDoneAtOf"/>): for a done one, when it entered its
    /// status, which is what a result must not be older than; for one reopened since, the last time it became done before
    /// that. Null for an issue never done.
    /// </summary>
    private static DateTimeOffset? DoneAtOf(ProvenIssue issue, IEnumerable<DateTime> movesIntoDone) =>
        Instant.Of(ProofRules.LastDoneAtOf(
            issue.Row.StatusKind(), issue.Issue.StatusEnteredAt, issue.Issue.DoneAt, movesIntoDone));

    /// <summary>Everyone who recorded a result of one of the issue's cases for this release, the latest first.</summary>
    private static List<Guid> RanBy(ProvenIssue issue) =>
        issue.Cases
            .SelectMany(item => item.OfTheStack)
            .OrderByDescending(execution => execution.ExecutedAt)
            .ThenByDescending(execution => execution.ExecutionId)
            .Select(execution => execution.ExecutedBy)
            .OfType<Guid>()
            .Distinct()
            .ToList();

    private static ProofStateOf StateOf(ProofState state) => state switch
    {
        ProofState.NO_CASES => ProofStateOf.NoCases,
        ProofState.TO_TEST => ProofStateOf.ToTest,
        ProofState.FAILING => ProofStateOf.Failing,
        ProofState.PROVEN => ProofStateOf.Proven,
        _ => throw new ArgumentOutOfRangeException(nameof(state), state, "No such proof state."),
    };

    private sealed record MoveIntoDone(Guid IssueId, DateTime At);
}

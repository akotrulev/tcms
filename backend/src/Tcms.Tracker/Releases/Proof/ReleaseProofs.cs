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
        var answer = new List<OpenReleaseProof>(open.Count);
        foreach (var found in open)
        {
            var proven = await proofs.ProveAsync(found.Release, found.StackName, cancellationToken);
            answer.Add(new OpenReleaseProof(
                found.Release.ProjectId,
                found.Release.Id,
                found.StackName,
                found.Release.Version,
                found.Release.TargetDate,
                proven.Issues.Select(issue => RowOf(issue, proven.Runs)).ToList()));
        }

        return answer;
    }

    private static IssueProof RowOf(ProvenIssue issue, IReadOnlyList<UnfinishedRun> runs)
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
            CaseResultRules.HoldingAll(runs, toRun.Select(item => item.Case.Id).ToList())?.RunId,
            DoneAtOf(issue),
            failed.Count == 0 ? null : Instant.Of(failed.Max(item => item.Result!.ExecutedAt)),
            RanBy(issue));
    }

    /// <summary>
    /// When a done issue entered its status, which is what a result must not be older than; for one reopened since, the
    /// only done instant its row keeps, the first. Null for an issue never done.
    /// </summary>
    private static DateTimeOffset? DoneAtOf(ProvenIssue issue) =>
        Instant.Of(issue.Row.StatusKind() == IssueStatusKind.DONE ? issue.Issue.StatusEnteredAt : issue.Issue.DoneAt);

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
}

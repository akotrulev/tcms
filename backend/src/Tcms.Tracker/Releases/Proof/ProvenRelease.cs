using Tcms.Http.Contract;
using Tcms.Tracker.Releases.Cases;
using IssueRow = Tcms.Tracker.Persistence.Issue;

namespace Tcms.Tracker.Releases.Proof;

/// <summary>The counted issues of one release with their proof, in the proof's order.</summary>
/// <param name="Runs">The unfinished runs of the release holding any of their cases, newest first.</param>
internal sealed record ProvenRelease(IReadOnlyList<ProvenIssue> Issues, IReadOnlyList<UnfinishedRun> Runs);

/// <summary>One counted issue: its rows, its linked cases by case key with each one's result, and what they prove.</summary>
internal sealed record ProvenIssue(ScopeRow Row, IssueRow Issue, IReadOnlyList<ReleaseCaseReader.Judged> Cases, ProofState State)
{
    public bool Built => Issue.ReleaseIncludedAt is not null;

    /// <param name="runs">The release's unfinished runs, newest first.</param>
    public UnfinishedRun? OpenRunAmong(IEnumerable<UnfinishedRun> runs) =>
        ProofRules.OpenRunOf(runs, Cases.Select(item => (item.Case.Id, item.Outcome)).ToList());

    public ProofFacts Facts() => new(Built, Issue.BlockedAt is not null, State, Cases.Select(item => item.Outcome).ToList());
}

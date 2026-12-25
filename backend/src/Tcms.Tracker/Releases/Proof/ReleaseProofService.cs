using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Issues;
using Tcms.Tracker.Releases.Cases;
using ProjectEntity = Tcms.Project.Persistence.Project;
using ReleaseRow = Tcms.Tracker.Persistence.Release;
using StackRow = Tcms.Tracker.Persistence.Stack;

namespace Tcms.Tracker.Releases.Proof;

/// <summary>
/// How a release's stories stand against their test cases (plan 051), for an open, cut or closed release, read with
/// <c>project:read</c> by people and tokens alike. Reading records nothing.
/// </summary>
internal sealed class ReleaseProofService(
    TcmsDbContext db,
    ProjectScope scope,
    ReleaseCaseReader reader,
    IPeopleDirectory people,
    ICompanyContext companyContext)
{
    private const string Read = "project:read";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    /// <summary>Null when there is no such release or the caller may not read its project.</summary>
    public async Task<ReleaseProof?> ReadAsync(Guid userId, Guid releaseId, CancellationToken cancellationToken)
    {
        using var activity = TrackerTelemetry.Source.StartActivity(TrackerTelemetry.ReleaseProofSpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, CompanyId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        activity?.SetTag(TrackerTelemetry.ReleaseTag, releaseId);
        try
        {
            if (await ReadableAsync(userId, releaseId, cancellationToken) is not { } release)
            {
                return null;
            }

            activity?.SetTag(TelemetryAttributes.ProjectId, release.ProjectId);
            var proof = await ViewAsync(release, cancellationToken);
            activity?.SetTag(TelemetryAttributes.Outcome, proof.Verdict.ToString().ToLowerInvariant());
            return proof;
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            activity.Failed(failure);
            throw;
        }
    }

    /// <summary>The release, when the caller holds <c>project:read</c> on its project.</summary>
    public async Task<ReleaseRow?> ReadableAsync(Guid userId, Guid releaseId, CancellationToken cancellationToken) =>
        await db.Set<ReleaseRow>().AsNoTracking()
                .SingleOrDefaultAsync(release => release.Id == releaseId, cancellationToken) is { } release
            && await scope.GateAsync(userId, release.ProjectId, Read, cancellationToken)
                is TrackerGate<ProjectEntity>.Allowed
            ? release
            : null;

    /// <summary>
    /// The counted issues of the release (<see cref="CountedSet"/>, spikes left out: a type that does not count toward
    /// completion) with their cases, a story's including those of its tasks. A fixed number of queries whatever the number
    /// of issues. Ungated.
    /// </summary>
    public async Task<ProvenRelease> ProveAsync(ReleaseRow release, string stackName, CancellationToken cancellationToken)
    {
        var rows = await db.RowsOfAsync(release, cancellationToken);
        var live = await db.LiveIssues().AsNoTracking()
            .Where(issue => issue.ReleaseId == release.Id)
            .ToListAsync(cancellationToken);
        var counted = rows.Select(row => row.Id).ToHashSet();
        var tasks = live.Where(issue => !counted.Contains(issue.Id)).ToLookup(issue => issue.ParentId.GetValueOrDefault());
        var rowsById = rows.Where(row => row.CountsTowardCompletion).ToDictionary(row => row.Id);
        var subjects = live
            .Where(issue => rowsById.ContainsKey(issue.Id))
            .Select(issue => new ReleaseCaseReader.Subject(issue, tasks[issue.Id].ToList()))
            .ToList();
        var catalogue = await IssueCatalogue.LoadAsync(db, [release.ProjectId], cancellationToken);
        var judged = await reader.JudgedAsync(release, stackName, subjects, catalogue, cancellationToken);
        var issues = subjects
            .Select(subject =>
            {
                var cases = judged[subject.Issue.Id];
                var state = ProofRules.StateOf(
                    subject.Issue.ReleaseIncludedAt is not null, cases.Select(item => item.Outcome).ToList());
                return new ProvenIssue(rowsById[subject.Issue.Id], subject.Issue, cases, state);
            })
            .OrderBy(issue => ProofRules.RankOf(issue.State))
            .ThenBy(issue => issue.Issue.KeySeq)
            .ToList();
        var caseIds = issues.SelectMany(issue => issue.Cases).Select(item => item.Case.Id).Distinct().ToList();
        return new ProvenRelease(issues, await reader.UnfinishedRunsAsync(release, stackName, caseIds, cancellationToken));
    }

    /// <summary>The stack's name, which is what a run names.</summary>
    public Task<string> StackNameAsync(ReleaseRow release, CancellationToken cancellationToken) =>
        db.Set<StackRow>().AsNoTracking()
            .Where(stack => stack.Id == release.StackId)
            .Select(stack => stack.Name)
            .SingleAsync(cancellationToken);

    private async Task<ReleaseProof> ViewAsync(ReleaseRow release, CancellationToken cancellationToken)
    {
        var stackName = await StackNameAsync(release, cancellationToken);
        var proven = await ProveAsync(release, stackName, cancellationToken);
        var known = await people.ResolveAsync(
            CompanyId,
            proven.Issues.Select(issue => issue.Issue.AssigneeId)
                .Concat(proven.Issues.SelectMany(issue => issue.Cases).Select(item => item.Result?.ExecutedBy))
                .OfType<Guid>()
                .ToHashSet(),
            cancellationToken);
        var facts = proven.Issues.Select(issue => issue.Facts()).ToList();
        return new ReleaseProof(
            issues: proven.Issues.Select(issue => ViewOf(issue, proven.Runs, known)).ToList(),
            openedAt: Instant.Of(release.CreatedAt),
            projectId: release.ProjectId,
            releaseId: release.Id,
            stackId: release.StackId,
            stackName: stackName,
            status: Enum.Parse<ReleaseStatus>(release.Status),
            targetDate: Instant.Day(release.TargetDate),
            totals: ProofRules.TotalsOf(facts),
            verdict: ProofRules.VerdictOf(facts),
            version: release.Version);
    }

    private static ProofIssue ViewOf(
        ProvenIssue issue, IReadOnlyList<UnfinishedRun> runs, IReadOnlyDictionary<Guid, UserRef> known)
    {
        var open = CaseResultRules.HoldingAll(runs, issue.Cases.Select(item => item.Case.Id).ToList());
        return new ProofIssue(
            assignee: issue.Issue.AssigneeId is { } assignee ? known.GetValueOrDefault(assignee) : null,
            blocked: issue.Issue.BlockedAt is not null,
            cases: issue.Cases.Select(item => ViewOf(item, known)).ToList(),
            key: issue.Row.Key,
            openRun: open is null ? null : new OpenRun2(open.RunId, open.RunKey),
            proof: issue.State,
            releaseState: issue.Built ? IssueReleaseState.IN : IssueReleaseState.TARGETING,
            statusName: issue.Row.StatusName,
            statusRole: issue.Row.StatusRef().Role,
            title: issue.Row.Title,
            typeName: issue.Row.TypeName);
    }

    private static ProofCase ViewOf(ReleaseCaseReader.Judged item, IReadOnlyDictionary<Guid, UserRef> known) =>
        new(
            build: item.Result?.Build,
            caseId: item.Case.Id,
            caseKey: item.Case.Key,
            estimatedDurationSec: item.Case.EstimatedDurationSec,
            executedAt: Instant.Of(item.Result?.ExecutedAt),
            executedBy: item.Result?.ExecutedBy is { } tester ? known.GetValueOrDefault(tester) : null,
            executionId: item.Result?.ExecutionId,
            lifecycleStatus: Enum.Parse<LifecycleStatus>(item.Case.LifecycleStatus),
            outcome: item.Outcome,
            runId: item.Result?.RunId,
            runKey: item.Result?.RunKey,
            title: item.Case.Title);
}

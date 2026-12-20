using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using ReleaseRow = Tcms.Tracker.Persistence.Release;
using VerificationLinkRow = Tcms.Tracker.Persistence.VerificationLink;

namespace Tcms.Tracker.Releases;

/// <summary>
/// The Java <c>ReadinessService</c>: every counted issue in the release, and every linked case passing for that release. The counted
/// set is <see cref="CountedSet"/>, read live from the issue tables but for <c>scopeAddedAfterCreation</c>, which only
/// <c>issue_fact.release_assigned_at</c> can answer and which therefore lags by an outbox tick. Results are matched on the
/// version's text and the stack's name (<see cref="ReleaseFacts"/>).
/// </summary>
internal sealed class ReadinessService(
    TcmsDbContext db, ProjectScope scope, ReleaseFacts facts, IPeopleDirectory people, ICompanyContext companyContext)
    : IReadinessService
{
    private const string Contribute = "project:contribute";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public async Task<TrackerGate<ReleaseReadiness>> ReadinessAsync(
        Guid userId, Guid releaseId, CancellationToken cancellationToken)
    {
        using var activity = TrackerTelemetry.Source.StartActivity(TrackerTelemetry.ReleaseReadinessSpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, CompanyId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        try
        {
            if (await db.ReleaseByIdAsync(releaseId, cancellationToken) is not { } release)
            {
                return new TrackerGate<ReleaseReadiness>.Unreachable();
            }

            activity?.SetTag(TelemetryAttributes.ProjectId, release.ProjectId);
            var gate = await scope.GatedAsync(
                userId, release.ProjectId, Contribute, _ => FullAsync(release, cancellationToken), cancellationToken);
            if (gate is TrackerGate<ReleaseReadiness>.Allowed allowed)
            {
                activity?.SetTag(TelemetryAttributes.Outcome, allowed.Value.Verdict.ToString().ToLowerInvariant());
            }

            return gate;
        }
        catch (Exception failure)
        {
            activity.Failed(failure);
            throw;
        }
    }

    /// <summary>A release's row in the list. Ungated: the caller has passed the project's <c>project:contribute</c>.</summary>
    public async Task<ReadinessSummary> SummaryOfAsync(ReleaseRow release, CancellationToken cancellationToken)
    {
        var core = await CoreOfAsync(release, cancellationToken);
        return new ReadinessSummary(
            casesFailed: core.Tests.Failed,
            casesPassed: core.Tests.Passed,
            hasRun: core.Tests.HasRun,
            linkedCases: core.Tests.LinkedCases,
            resultsWithoutStack: core.Tests.ResultsWithoutStack,
            storiesDone: core.Stories.Done,
            storiesTotal: core.Stories.Total,
            verdict: core.Verdict);
    }

    /// <summary>Each epic's completion percentage, by epic id. Ungated.</summary>
    public async Task<IReadOnlyDictionary<Guid, int?>> PercentagesOfAsync(
        IReadOnlyCollection<Guid> epicIds, CancellationToken cancellationToken)
    {
        if (epicIds.Count == 0)
        {
            return new Dictionary<Guid, int?>();
        }

        var wanted = epicIds.ToArray();

        // backend/src/main/java/com/tcms/tracker/release/ReadinessService.java:377
        var children = await db.Database.SqlQuery<EpicChild>(
            $"""
            SELECT c.parent_id AS "ParentId", ct.counts_toward_completion AS "CountsTowardCompletion", cs.kind AS "Kind",
                   c.estimate_hours AS "EstimateHours"
              FROM issue            c
              JOIN issue_type       ct ON ct.id = c.type_id
              JOIN issue_status     cs ON cs.id = c.status_id
             WHERE c.parent_id = ANY({wanted})
               AND c.deleted_at IS NULL
            """).ToListAsync(cancellationToken);
        return ReadinessRules.Percentages(epicIds, children);
    }

    private async Task<ReleaseReadiness> FullAsync(ReleaseRow release, CancellationToken cancellationToken)
    {
        var core = await CoreOfAsync(release, cancellationToken);
        return new ReleaseReadiness(
            blockers: ReadinessRules.Blockers(core.Rows, core.CasesByIssue, core.Cases, core.Results, core.Tests.HasRun),
            epics: await EpicsOfAsync(release, cancellationToken),
            releaseId: release.Id,
            scopeAddedAfterCreation: ScopeAdded(release, core.Rows),
            status: Enum.Parse<ReleaseStatus>(release.Status),
            stories: core.Stories,
            tests: core.Tests,
            verdict: core.Verdict,
            version: release.Version);
    }

    /// <summary>
    /// The two halves and the verdict. A case linked and then deleted keeps its link row, having no foreign key, so only the
    /// cases that still exist are counted.
    /// </summary>
    private async Task<Core> CoreOfAsync(ReleaseRow release, CancellationToken cancellationToken)
    {
        var rows = await db.RowsOfAsync(release, cancellationToken);
        var casesByIssue = await LinkedCasesOfAsync(rows, cancellationToken);
        var linked = casesByIssue.SelectMany(issue => issue).ToHashSet();
        var cases = await facts.CasesOfAsync(release.ProjectId, linked, cancellationToken);
        var live = cases.Keys.ToList();
        var resultScope = new ResultScope(release.ProjectId, release.StackId, release.Version);
        var results = await facts.LatestPerCaseForReleaseAsync(resultScope, live, cancellationToken);
        var run = results.Count == 0
            ? null
            : await facts.LatestRunForReleaseAsync(resultScope, live, cancellationToken);

        var stories = ReadinessRules.Stories(rows);
        var tests = ReadinessRules.Tests(
            live.Count,
            results.Values.ToList(),
            run,
            await ExecutorOfAsync(run, cancellationToken),
            await facts.ResultsWithoutStackAsync(resultScope, cancellationToken));
        return new Core(stories, tests, ReadinessRules.Verdict(stories, tests), rows, results, cases, casesByIssue);
    }

    private async Task<UserRef?> ExecutorOfAsync(RunRef? run, CancellationToken cancellationToken) =>
        run?.ExecutedBy is { } executor
            ? (await people.ResolveAsync(CompanyId, new HashSet<Guid> { executor }, cancellationToken)).GetValueOrDefault(executor)
            : null;

    /// <summary>The epics with a descendant targeting or in the release, in roadmap order.</summary>
    private async Task<IReadOnlyList<RoadmapEpic>> EpicsOfAsync(ReleaseRow release, CancellationToken cancellationToken)
    {
        var reached = (await db.EpicPlacementsOfAsync(release.ProjectId, cancellationToken))
            .Where(placement => placement.ReleaseId == release.Id)
            .Select(placement => placement.EpicId)
            .ToHashSet();
        var epics = (await db.EpicsOfAsync(release.ProjectId, cancellationToken)).Where(epic => reached.Contains(epic.Id)).ToList();
        var percentages = await PercentagesOfAsync(epics.Select(epic => epic.Id).ToList(), cancellationToken);
        return epics.Select(epic => RoadmapLanes.ViewOf(epic, percentages)).ToList();
    }

    private static int ScopeAdded(ReleaseRow release, IReadOnlyList<ScopeRow> rows) =>
        rows.Count(row => row.AssignedAt > release.CreatedAt);

    private async Task<ILookup<Guid, Guid>> LinkedCasesOfAsync(
        IReadOnlyList<ScopeRow> rows, CancellationToken cancellationToken)
    {
        var counted = rows.Select(row => row.Id).ToList();
        var links = await db.Set<VerificationLinkRow>().AsNoTracking()
            .Where(link => link.TargetType == VerificationLinkRow.TestCase && counted.Contains(link.IssueId))
            .OrderBy(link => link.IssueId).ThenBy(link => link.TargetId)
            .ToListAsync(cancellationToken);
        return links.ToLookup(link => link.IssueId, link => link.TargetId);
    }

    private sealed record Core(
        ReleaseStories Stories,
        ReleaseTests Tests,
        ReleaseVerdict Verdict,
        IReadOnlyList<ScopeRow> Rows,
        IReadOnlyDictionary<Guid, VersionResult> Results,
        IReadOnlyDictionary<Guid, CaseRef> Cases,
        ILookup<Guid, Guid> CasesByIssue);
}

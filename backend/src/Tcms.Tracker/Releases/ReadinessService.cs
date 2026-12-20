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
/// The Java <c>ReadinessService</c>: every counted story done, and every linked case passing for that version. All of it is read
/// live from the issue tables but <c>scopeAddedAfterCreation</c>, which only <c>issue_fact.release_assigned_at</c> can answer and
/// which therefore lags by an outbox tick. The SQL is the Java's, each with its <c>file:line</c> (plan 030 D8).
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
            epics: await EpicsOfAsync(core.Rows, cancellationToken),
            releaseId: release.Id,
            scopeAddedAfterCreation: await ScopeAddedAsync(release, cancellationToken),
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
        var rows = await ScopeOfAsync(release, cancellationToken);
        var casesByIssue = await LinkedCasesOfAsync(rows, cancellationToken);
        var linked = casesByIssue.SelectMany(issue => issue).ToHashSet();
        var cases = await facts.CasesOfAsync(release.ProjectId, linked, cancellationToken);
        var live = cases.Keys.ToList();
        var results = await facts.LatestPerCaseForVersionAsync(release.ProjectId, release.Version, live, cancellationToken);
        var run = results.Count == 0
            ? null
            : await facts.LatestRunForVersionAsync(release.ProjectId, release.Version, live, cancellationToken);

        var stories = ReadinessRules.Stories(rows);
        var tests = ReadinessRules.Tests(live.Count, results.Values.ToList(), run, await ExecutorOfAsync(run, cancellationToken));
        return new Core(stories, tests, ReadinessRules.Verdict(stories, tests), rows, results, cases, casesByIssue);
    }

    private async Task<UserRef?> ExecutorOfAsync(RunRef? run, CancellationToken cancellationToken) =>
        run?.ExecutedBy is { } executor
            ? (await people.ResolveAsync(CompanyId, new HashSet<Guid> { executor }, cancellationToken)).GetValueOrDefault(executor)
            : null;

    private async Task<IReadOnlyList<RoadmapEpic>> EpicsOfAsync(
        IReadOnlyList<ScopeRow> rows, CancellationToken cancellationToken)
    {
        var epics = rows
            .Where(row => row.IsEpic())
            .Select(row => new EpicRow(row.Id, row.Key, row.Title, row.StartDate, row.TargetDate, row.Kind))
            .ToList();
        var percentages = await PercentagesOfAsync(epics.Select(epic => epic.Id).ToList(), cancellationToken);
        return epics.Select(epic => RoadmapLanes.ViewOf(epic, percentages)).ToList();
    }

    private async Task<int> ScopeAddedAsync(ReleaseRow release, CancellationToken cancellationToken)
    {
        // backend/src/main/java/com/tcms/tracker/release/ReadinessService.java:398
        var counted = await db.Database.SqlQuery<long>(
            $"""
            SELECT count(*) AS "Value"
              FROM issue_fact f
             WHERE f.project_id = {release.ProjectId}
               AND f.release_id = {release.Id}
               AND f.deleted_at IS NULL
               AND f.type_level = 'STORY'
               AND f.counts_toward_completion
               AND f.release_assigned_at > {release.CreatedAt}
            """).ToListAsync(cancellationToken);
        return checked((int)counted[0]);
    }

    private async Task<ILookup<Guid, Guid>> LinkedCasesOfAsync(
        IReadOnlyList<ScopeRow> rows, CancellationToken cancellationToken)
    {
        var counted = rows.Where(row => row.IsCountedStory()).Select(row => row.Id).ToList();
        var links = await db.Set<VerificationLinkRow>().AsNoTracking()
            .Where(link => link.TargetType == VerificationLinkRow.TestCase && counted.Contains(link.IssueId))
            .OrderBy(link => link.IssueId).ThenBy(link => link.TargetId)
            .ToListAsync(cancellationToken);
        return links.ToLookup(link => link.IssueId, link => link.TargetId);
    }

    /// <summary>In workflow order, which is the order somebody works down the blockers.</summary>
    private async Task<IReadOnlyList<ScopeRow>> ScopeOfAsync(ReleaseRow release, CancellationToken cancellationToken) =>
        // backend/src/main/java/com/tcms/tracker/release/ReadinessService.java:422
        await db.Database.SqlQuery<ScopeRow>(
            $"""
            SELECT i.id AS "Id", i.issue_key AS "Key", i.title AS "Title",
                   t.id AS "TypeId", t.name AS "TypeName", t.level AS "Level",
                   t.counts_toward_completion AS "CountsTowardCompletion",
                   s.id AS "StatusId", s.name AS "StatusName", s.kind AS "Kind", s."position" AS "Position",
                   s.blocking AS "Blocking",
                   i.estimate_hours AS "EstimateHours", i.start_date AS "StartDate", i.target_date AS "TargetDate"
              FROM issue            i
              JOIN issue_type       t ON t.id = i.type_id
              JOIN issue_status     s ON s.id = i.status_id
             WHERE i.project_id = {release.ProjectId}
               AND i.release_id = {release.Id}
               AND i.deleted_at IS NULL
             ORDER BY s."position", i.key_seq
            """).ToListAsync(cancellationToken);

    private sealed record Core(
        ReleaseStories Stories,
        ReleaseTests Tests,
        ReleaseVerdict Verdict,
        IReadOnlyList<ScopeRow> Rows,
        IReadOnlyDictionary<Guid, VersionResult> Results,
        IReadOnlyDictionary<Guid, CaseRef> Cases,
        ILookup<Guid, Guid> CasesByIssue);
}

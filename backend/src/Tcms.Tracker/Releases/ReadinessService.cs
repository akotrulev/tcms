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

    /// <summary>
    /// Each release's row in the list, by release id, in the same number of queries for one release as for many. The releases
    /// are of one project. Ungated: the caller has passed the project's <c>project:contribute</c>.
    /// </summary>
    public async Task<IReadOnlyDictionary<Guid, ReadinessSummary>> SummariesOfAsync(
        IReadOnlyCollection<ReleaseRow> releases, CancellationToken cancellationToken) =>
        (await CoresOfAsync(releases, cancellationToken)).ToDictionary(
            core => core.Key,
            core => new ReadinessSummary(
                casesFailed: core.Value.Tests.Failed,
                casesPassed: core.Value.Tests.Passed,
                hasRun: core.Value.Tests.HasRun,
                linkedCases: core.Value.Tests.LinkedCases,
                resultsWithoutStack: core.Value.Tests.ResultsWithoutStack,
                storiesDone: core.Value.Stories.Done,
                storiesTotal: core.Value.Stories.Total,
                verdict: core.Value.Verdict));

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
        var core = (await CoresOfAsync([release], cancellationToken))[release.Id];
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
    /// The two halves and the verdict of each release, by release id. A case linked and then deleted keeps its link row, having
    /// no foreign key, so only the cases that still exist are counted. An issue is in one release, so its links are too; a case
    /// may be linked from several, and each release reads its own results of it.
    /// </summary>
    private async Task<IReadOnlyDictionary<Guid, Core>> CoresOfAsync(
        IReadOnlyCollection<ReleaseRow> releases, CancellationToken cancellationToken)
    {
        if (releases.Count == 0)
        {
            return new Dictionary<Guid, Core>();
        }

        var projectId = releases.Select(release => release.ProjectId).Distinct().Single();
        var rows = await db.RowsOfAsync(releases, cancellationToken);
        var casesByIssue = await LinkedCasesOfAsync(rows.SelectMany(release => release).ToList(), cancellationToken);
        var cases = await facts.CasesOfAsync(
            projectId, casesByIssue.SelectMany(issue => issue).ToHashSet(), cancellationToken);
        var live = releases
            .SelectMany(
                release => rows[release.Id].SelectMany(row => casesByIssue[row.Id]).Where(cases.ContainsKey).Distinct(),
                (release, caseId) => (ReleaseId: release.Id, CaseId: caseId))
            .ToLookup(linked => linked.ReleaseId, linked => linked.CaseId);
        var scopes = releases.Select(release => new ResultScope(release.Id, release.StackId, release.Version)).ToList();
        var results = await facts.LatestPerCaseForReleasesAsync(projectId, scopes, live, cancellationToken);
        var runs = results.Count == 0
            ? new Dictionary<Guid, RunRef>()
            : await facts.LatestRunForReleasesAsync(projectId, scopes, live, cancellationToken);
        var executors = await ExecutorsOfAsync(runs.Values, cancellationToken);
        var withoutStack = await facts.ResultsWithoutStackAsync(projectId, scopes, cancellationToken);

        return releases.ToDictionary(release => release.Id, release =>
        {
            var counted = rows[release.Id].ToList();
            var latest = results[release.Id].ToDictionary(result => result.CaseId);
            var run = runs.GetValueOrDefault(release.Id);
            var stories = ReadinessRules.Stories(counted);
            var tests = ReadinessRules.Tests(
                live[release.Id].Count(),
                latest.Values.ToList(),
                run,
                run?.ExecutedBy is { } executor ? executors.GetValueOrDefault(executor) : null,
                withoutStack.GetValueOrDefault(release.Id));
            return new Core(stories, tests, ReadinessRules.Verdict(stories, tests), counted, latest, cases, casesByIssue);
        });
    }

    private async Task<IReadOnlyDictionary<Guid, UserRef>> ExecutorsOfAsync(
        IEnumerable<RunRef> runs, CancellationToken cancellationToken)
    {
        var executors = runs.Select(run => run.ExecutedBy).OfType<Guid>().ToHashSet();
        return executors.Count == 0
            ? new Dictionary<Guid, UserRef>()
            : await people.ResolveAsync(CompanyId, executors, cancellationToken);
    }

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

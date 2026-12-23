using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Attachments;
using Tcms.Tracker.Issues;
using Tcms.Tracker.Releases.Cases;
using Tcms.Tracker.Releases.Findings;
using Tcms.Tracker.Releases.Runs;
using Tcms.Tracker.Sorting;
using IssueRow = Tcms.Tracker.Persistence.Issue;
using AttachmentRow = Tcms.Storage.Persistence.Attachment;
using ReleaseCheckRow = Tcms.Tracker.Persistence.ReleaseCheck;
using ReleaseFindingRow = Tcms.Tracker.Persistence.ReleaseFinding;
using ReleasePackEntryRow = Tcms.Tracker.Persistence.ReleasePackEntry;
using ReleaseAreaRow = Tcms.Tracker.Persistence.ReleaseArea;
using ReleaseAreaView = Tcms.Http.Contract.ReleaseArea;
using ReleaseRow = Tcms.Tracker.Persistence.Release;
using RunbookRunRow = Tcms.Tracker.Persistence.RunbookRun;
using StackRow = Tcms.Tracker.Persistence.Stack;

namespace Tcms.Tracker.Releases;

/// <summary>
/// One release as testers read it (plan 041): the counted issues in it with their values read live, the tasks under each, the
/// release areas some issue reads as, what runbook runs reported (plan 045) and what they found (plan 046). Ungated: the caller
/// has passed the project gate.
/// </summary>
internal sealed class ReleaseContentsReader(
    TcmsDbContext db,
    IProjectClassification classification,
    IReleaseAreaLimits limits,
    IPeopleDirectory people,
    IssueNeedReader needReader,
    CheckFiles checkFiles,
    ReleaseCheckViews checkViews,
    ReleaseCaseReader caseReader,
    ICompanyContext companyContext)
{
    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public async Task<ReleaseContents> ReadAsync(ReleaseRow release, CancellationToken cancellationToken) =>
        (await ReadWithNeedsAsync(release, cancellationToken)).Contents;

    /// <summary><see cref="ReadAsync"/>, with every need that has an end among the release's issues, the listed tasks included.</summary>
    public async Task<(ReleaseContents Contents, IssueNeeds Needs)> ReadWithNeedsAsync(
        ReleaseRow release, CancellationToken cancellationToken)
    {
        var held = await ReleaseIssues.ReadAsync(db, release, cancellationToken);
        var (listed, tasks) = held;
        var needs = await needReader.ReadAsync(held.AllIds(), cancellationToken);
        var rows = await db.Set<ReleaseAreaRow>().AsNoTracking()
            .Where(area => area.ReleaseId == release.Id)
            .ToListAsync(cancellationToken);
        var dimensions = await classification.VocabularyAsync(release.ProjectId, cancellationToken);
        var lists = SortingLists.Of(dimensions);
        var vocabulary = SortingVocabulary.Of(dimensions);
        var catalogue = await IssueCatalogue.LoadAsync(db, [release.ProjectId], cancellationToken);
        var verdicts = await db.CurrentVerdictsAsync(release.Id, cancellationToken);
        var attached = await checkFiles.OfChecksAsync(verdicts.Values.Select(check => check.Id).ToList(), cancellationToken);
        var everyone = await people.ResolveAsync(
            CompanyId,
            listed.Select(issue => issue.AssigneeId)
                .Concat(rows.Select(row => row.OwnerId))
                .Concat(verdicts.Values.Select(check => (Guid?)check.CreatedBy))
                .Append(release.CutBy)
                .Append(release.ProductionBy)
                .Append(release.ClosedBy)
                .OfType<Guid>()
                .ToHashSet(),
            cancellationToken);
        var partsByArea = rows.ToLookup(row => row.AreaId, row => (int)row.Part);
        var issues = listed
            .Select(issue =>
            {
                var area = lists.LiveArea(issue.AreaId);
                return (
                    Row: issue,
                    Area: area,
                    Audience: lists.LiveAudience(issue.AudienceId),
                    Part: CutRules.PartOf(issue.ReleasePart, issue.ReleasePartAreaId, area, partsByArea[area].ToList()));
            })
            .OrderBy(issue => lists.AudiencePosition(issue.Audience) ?? int.MaxValue)
            .ThenBy(issue => lists.AreaPosition(issue.Area) ?? int.MaxValue)
            .ThenBy(issue => issue.Part)
            .ThenBy(issue => issue.Row.KeySeq)
            .ToList();
        var stackName = await db.Set<StackRow>().AsNoTracking()
            .Where(stack => stack.Id == release.StackId)
            .Select(stack => stack.Name)
            .SingleAsync(cancellationToken);
        var runs = await db.Set<RunbookRunRow>().AsNoTracking()
            .Where(run => run.ReleaseId == release.Id)
            .Select(run => new { run.Id, run.AreaId, run.Part, run.Number, run.Status })
            .ToListAsync(cancellationToken);
        var runNumbers = runs.ToDictionary(run => run.Id, run => run.Number);
        var runsByArea = runs.ToLookup(run => (Area: run.AreaId, Part: (int)run.Part), run => run.Status);
        var listedIds = listed.Select(issue => issue.Id).ToList();
        var reports = await db.RunReportsAsync(release.Id, listedIds, cancellationToken);
        var answeredAt = await db.AnsweredAtAsync(release.Id, listedIds, cancellationToken);
        var marks = listedIds.ToDictionary(
            id => id,
            id => RunMarkRules.Of([.. reports[id]], answeredAt.TryGetValue(id, out var at) ? at : null));
        var tested = held.ForTesting(verdicts, catalogue);
        var states = tested.ToDictionary(issue => issue.Id, issue => issue.State);
        var cases = await caseReader.CountsAsync(release, stackName, held, catalogue, cancellationToken);
        var issuesByArea = issues.ToLookup(issue => (issue.Area, issue.Part), issue => issue.Row.Id);
        var written = (await db.Set<ReleasePackEntryRow>().AsNoTracking()
                .Where(entry => entry.ReleaseId == release.Id)
                .Select(entry => entry.IssueId)
                .ToListAsync(cancellationToken))
            .ToHashSet();
        var findings = await db.FindingMarksAsync(finding => finding.ReleaseId == release.Id, cancellationToken);
        var foundIn = findings.ToLookup(finding => finding.FoundInIssueId);
        var findingNumbers = findings.ToDictionary(finding => finding.Mark.Id, finding => finding.Mark.Number);
        var rowsByArea = rows.ToDictionary(row => (Area: row.AreaId, Part: (int)row.Part));

        var contents = new ReleaseContents(
            areaLimit: await limits.OfAsync(release.ProjectId, cancellationToken),
            areas: lists.Areas.Where(value => issues.Any(issue => issue.Area == value.Id)).ToList(),
            audiences: lists.Audiences.Where(value => issues.Any(issue => issue.Audience == value.Id)).ToList(),
            carried: await CarriedAsync(
                release, stackName, verdicts, attached, runNumbers, findingNumbers, everyone, cancellationToken),
            closedAt: Instant.Of(release.ClosedAt),
            closedBy: PersonOf(everyone, release.ClosedBy),
            cutAt: Instant.Of(release.CutAt),
            cutBy: PersonOf(everyone, release.CutBy),
            issues: issues
                .Select(issue =>
                {
                    var check = verdicts.GetValueOrDefault(issue.Row.Id);
                    return ViewOf(
                        issue.Row, issue.Area, issue.Audience, issue.Part, tasks[issue.Row.Id], states[issue.Row.Id],
                        check is null
                            ? null
                            : SummaryOf(
                                check, release, stackName, attached[check.Id].Count(), RunNumberOf(check, runNumbers),
                                FindingNumberOf(check, findingNumbers), everyone),
                        cases[issue.Row.Id], FindingsUnder(issue.Row.Id, tasks[issue.Row.Id], foundIn),
                        marks[issue.Row.Id], catalogue, vocabulary, everyone, needs);
                })
                .ToList(),
            openFindingCount: findings.Count(finding => finding.Mark.Status == FindingStatus.OPEN),
            productionAt: Instant.Of(release.ProductionAt),
            productionBy: PersonOf(everyone, release.ProductionBy),
            releaseAreas: release.Status == nameof(ReleaseStatus.OPEN)
                ? []
                : issuesByArea
                    .OrderBy(area => lists.AreaPosition(area.Key.Area) ?? int.MaxValue)
                    .ThenBy(area => area.Key.Part)
                    .Select(area => AreaOf(
                        area.Key.Area, area.Key.Part, rowsByArea.GetValueOrDefault(area.Key), [.. area.Select(id => states[id])],
                        area.Count(written.Contains), [.. runsByArea[area.Key]], everyone))
                    .ToList(),
            releaseId: release.Id,
            smokeTest: await checkViews.CurrentSmokeTestAsync(release, cancellationToken),
            stackId: release.StackId,
            stackName: stackName,
            status: Enum.Parse<ReleaseStatus>(release.Status),
            testing: TestStateRules.TestingOf(release.Status == nameof(ReleaseStatus.OPEN) ? [] : tested),
            version: release.Version,
            waitingCount: marks.Values.Count(mark => mark?.Waiting is not null));
        return (contents, needs);
    }

    private static ReleaseIssue ViewOf(
        IssueRow issue,
        Guid? area,
        Guid? audience,
        int part,
        IEnumerable<IssueRow> tasks,
        IssueTestState testState,
        TestVerdictSummary? verdict,
        CaseCounts cases,
        IReadOnlyList<FindingMark> findings,
        RunMark? run,
        IssueCatalogue catalogue,
        SortingVocabulary vocabulary,
        IReadOnlyDictionary<Guid, UserRef> everyone,
        IssueNeeds needs) =>
        new(
            areaId: area,
            assignee: PersonOf(everyone, issue.AssigneeId),
            audienceId: audience,
            cases: cases,
            findings: findings,
            key: issue.IssueKey,
            mergeWaiting: IssueViews.MergeWaitingOf(issue),
            mustTest: issue.MustTest,
            needs: needs.NeedsOf(issue.Id),
            part: part,
            priority: Enum.Parse<Priority>(issue.Priority),
            proposedArea: issue.ProposedArea,
            run: run,
            sortingPending: SortRequest.IsWaiting(issue),
            status: IssueCatalogue.Ref(catalogue.Statuses[issue.StatusId]),
            suggested: SortingMarks.Suggested(SortingState.Of(issue), vocabulary),
            summary: issue.Summary,
            tasks: tasks
                .Select(task => new Tasks(
                    task.IssueKey, task.MustTest, needs.NeedsOf(task.Id), task.Title, IssueCatalogue.Ref(catalogue.Types[task.TypeId])))
                .ToList(),
            testState: testState,
            title: issue.Title,
            type: IssueCatalogue.Ref(catalogue.Types[issue.TypeId]),
            verdict: verdict);

    /// <summary>What was found in an issue and in the tasks under it, by number.</summary>
    internal static IReadOnlyList<FindingMark> FindingsUnder(
        Guid issueId, IEnumerable<IssueRow> tasks, ILookup<Guid?, PlacedFinding> foundIn) =>
        [.. tasks.Select(task => task.Id).Prepend(issueId)
            .SelectMany(id => foundIn[id])
            .Select(finding => finding.Mark)
            .OrderBy(mark => mark.Number)];

    /// <summary>One area or part that has issues; one nobody has written a row for has no owner, name or start.</summary>
    /// <param name="runStatuses">The status of each run started on the part, the abandoned ones included.</param>
    internal static ReleaseAreaView AreaOf(
        Guid? area,
        int part,
        ReleaseAreaRow? row,
        IReadOnlyCollection<IssueTestState> states,
        int sheetsWritten,
        IReadOnlyCollection<string> runStatuses,
        IReadOnlyDictionary<Guid, UserRef> everyone) =>
        new(
            area, row?.Name, PersonOf(everyone, row?.OwnerId), part, runCount: runStatuses.Count,
            running: runStatuses.Contains(nameof(RunbookRunStatus.RUNNING)),
            sheetTotal: states.Count, sheetWritten: sheetsWritten,
            Instant.Of(row?.TestingStartedAt),
            TestStateRules.AreaStateOf(states, row?.TestingStartedAt is not null));

    /// <summary>Issues with a verdict in this release that are now in or targeting another, by issue number.</summary>
    private async Task<IReadOnlyList<CarriedIssue>> CarriedAsync(
        ReleaseRow release,
        string stackName,
        IReadOnlyDictionary<Guid, ReleaseCheckRow> verdicts,
        ILookup<Guid, AttachmentRow> attached,
        IReadOnlyDictionary<Guid, int> runNumbers,
        IReadOnlyDictionary<Guid, int> findingNumbers,
        IReadOnlyDictionary<Guid, UserRef> everyone,
        CancellationToken cancellationToken)
    {
        var tested = verdicts.Keys.ToList();
        var moved = await db.LiveIssues().AsNoTracking()
            .Where(issue => tested.Contains(issue.Id) && issue.ReleaseId != null && issue.ReleaseId != release.Id)
            .OrderBy(issue => issue.KeySeq)
            .Select(issue => new { issue.Id, issue.IssueKey, issue.Title, issue.ReleaseId })
            .ToListAsync(cancellationToken);
        var releaseIds = moved.Select(issue => issue.ReleaseId.GetValueOrDefault()).Distinct().ToList();
        var versions = await db.Set<ReleaseRow>().AsNoTracking()
            .Where(other => releaseIds.Contains(other.Id))
            .ToDictionaryAsync(other => other.Id, other => other.Version, cancellationToken);
        return moved
            .Select(issue =>
            {
                var check = verdicts[issue.Id];
                var now = issue.ReleaseId.GetValueOrDefault();
                return new CarriedIssue(
                    issue.IssueKey, now, issue.Title,
                    SummaryOf(
                        check, release, stackName, attached[check.Id].Count(), RunNumberOf(check, runNumbers),
                        FindingNumberOf(check, findingNumbers), everyone),
                    versions[now]);
            })
            .ToList();
    }

    /// <summary>A check as the release page and a part's sheet summarise it.</summary>
    internal static TestVerdictSummary SummaryOf(
        ReleaseCheckRow check,
        ReleaseRow release,
        string stackName,
        int fileCount,
        int? runNumber,
        int? findingNumber,
        IReadOnlyDictionary<Guid, UserRef> everyone) =>
        new(
            byRun: check.ByRun,
            @checked: check.Surface,
            fileCount: fileCount,
            findingId: check.FindingId,
            findingNumber: findingNumber,
            id: check.Id,
            note: check.Note,
            recordedAt: Instant.Of(check.CreatedAt),
            recordedBy: everyone[check.CreatedBy],
            releaseId: release.Id,
            result: check.Outcome,
            runId: check.RunId,
            runNumber: runNumber,
            stackName: stackName,
            version: release.Version);

    private static int? RunNumberOf(ReleaseCheckRow check, IReadOnlyDictionary<Guid, int> runNumbers) =>
        check.RunId is { } run ? runNumbers[run] : null;

    /// <summary>A check's finding is one of its release's, so it is among those read.</summary>
    private static int? FindingNumberOf(ReleaseCheckRow check, IReadOnlyDictionary<Guid, int> findingNumbers) =>
        check.FindingId is { } finding ? findingNumbers[finding] : null;

    private static UserRef? PersonOf(IReadOnlyDictionary<Guid, UserRef> everyone, Guid? userId) =>
        userId is { } id ? everyone.GetValueOrDefault(id) : null;
}

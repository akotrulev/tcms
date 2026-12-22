using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Issues;
using Tcms.Tracker.Sorting;
using IssueRow = Tcms.Tracker.Persistence.Issue;
using ReleaseAreaRow = Tcms.Tracker.Persistence.ReleaseArea;
using ReleaseAreaView = Tcms.Http.Contract.ReleaseArea;
using ReleaseRow = Tcms.Tracker.Persistence.Release;
using StackRow = Tcms.Tracker.Persistence.Stack;

namespace Tcms.Tracker.Releases;

/// <summary>
/// One release as testers read it (plan 041): the counted issues in it with their values read live, the tasks under each, and the
/// release areas some issue reads as. Ungated: the caller has passed the project gate.
/// </summary>
internal sealed class ReleaseContentsReader(
    TcmsDbContext db,
    IProjectClassification classification,
    IReleaseAreaLimits limits,
    IPeopleDirectory people,
    IssueNeedReader needReader,
    ICompanyContext companyContext)
{
    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public async Task<ReleaseContents> ReadAsync(ReleaseRow release, CancellationToken cancellationToken) =>
        (await ReadWithNeedsAsync(release, cancellationToken)).Contents;

    /// <summary><see cref="ReadAsync"/>, with every need that has an end among the release's issues, the listed tasks included.</summary>
    public async Task<(ReleaseContents Contents, IssueNeeds Needs)> ReadWithNeedsAsync(
        ReleaseRow release, CancellationToken cancellationToken)
    {
        var listedIds = (await db.InReleaseIdsAsync(release, cancellationToken)).ToHashSet();
        var included = await db.LiveIssues().AsNoTracking()
            .Where(issue => issue.ReleaseId == release.Id && issue.ReleaseIncludedAt != null)
            .OrderBy(issue => issue.KeySeq)
            .ToListAsync(cancellationToken);
        var listed = included.Where(issue => listedIds.Contains(issue.Id)).ToList();
        var tasks = included.Where(issue => !listedIds.Contains(issue.Id))
            .ToLookup(issue => issue.ParentId.GetValueOrDefault());
        var needs = await needReader.ReadAsync(included.Select(issue => issue.Id).ToList(), cancellationToken);
        var rows = await db.Set<ReleaseAreaRow>().AsNoTracking()
            .Where(area => area.ReleaseId == release.Id)
            .ToListAsync(cancellationToken);
        var dimensions = await classification.VocabularyAsync(release.ProjectId, cancellationToken);
        var lists = SortingLists.Of(dimensions);
        var vocabulary = SortingVocabulary.Of(dimensions);
        var catalogue = await IssueCatalogue.LoadAsync(db, [release.ProjectId], cancellationToken);
        var everyone = await people.ResolveAsync(
            CompanyId,
            listed.Select(issue => issue.AssigneeId)
                .Concat(rows.Select(row => row.OwnerId))
                .Append(release.CutBy)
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
        var shown = issues.Select(issue => (issue.Area, issue.Part)).ToHashSet();
        var stackName = await db.Set<StackRow>().AsNoTracking()
            .Where(stack => stack.Id == release.StackId)
            .Select(stack => stack.Name)
            .SingleAsync(cancellationToken);

        var contents = new ReleaseContents(
            areaLimit: await limits.OfAsync(release.ProjectId, cancellationToken),
            areas: lists.Areas.Where(value => issues.Any(issue => issue.Area == value.Id)).ToList(),
            audiences: lists.Audiences.Where(value => issues.Any(issue => issue.Audience == value.Id)).ToList(),
            cutAt: Instant.Of(release.CutAt),
            cutBy: PersonOf(everyone, release.CutBy),
            issues: issues
                .Select(issue => ViewOf(
                    issue.Row, issue.Area, issue.Audience, issue.Part, tasks[issue.Row.Id], catalogue, vocabulary, everyone, needs))
                .ToList(),
            releaseAreas: rows.Where(row => shown.Contains((row.AreaId, row.Part)))
                .OrderBy(row => lists.AreaPosition(row.AreaId) ?? int.MaxValue)
                .ThenBy(row => row.Part)
                .Select(row => new ReleaseAreaView(row.AreaId, row.Name, PersonOf(everyone, row.OwnerId), row.Part))
                .ToList(),
            releaseId: release.Id,
            stackId: release.StackId,
            stackName: stackName,
            status: Enum.Parse<ReleaseStatus>(release.Status),
            version: release.Version);
        return (contents, needs);
    }

    private static ReleaseIssue ViewOf(
        IssueRow issue,
        Guid? area,
        Guid? audience,
        int part,
        IEnumerable<IssueRow> tasks,
        IssueCatalogue catalogue,
        SortingVocabulary vocabulary,
        IReadOnlyDictionary<Guid, UserRef> everyone,
        IssueNeeds needs) =>
        new(
            areaId: area,
            assignee: PersonOf(everyone, issue.AssigneeId),
            audienceId: audience,
            key: issue.IssueKey,
            needs: needs.NeedsOf(issue.Id),
            part: part,
            priority: Enum.Parse<Priority>(issue.Priority),
            proposedArea: issue.ProposedArea,
            sortingPending: SortRequest.IsWaiting(issue),
            suggested: SortingMarks.Suggested(SortingState.Of(issue), vocabulary),
            summary: issue.Summary,
            tasks: tasks
                .Select(task => new Tasks(task.IssueKey, needs.NeedsOf(task.Id), task.Title, IssueCatalogue.Ref(catalogue.Types[task.TypeId])))
                .ToList(),
            title: issue.Title,
            type: IssueCatalogue.Ref(catalogue.Types[issue.TypeId]));

    private static UserRef? PersonOf(IReadOnlyDictionary<Guid, UserRef> everyone, Guid? userId) =>
        userId is { } id ? everyone.GetValueOrDefault(id) : null;
}

using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Issues;
using Tcms.Tracker.Releases.Packs;
using CommentRow = Tcms.Tracker.Persistence.IssueComment;
using IssueRow = Tcms.Tracker.Persistence.Issue;
using ReleasePackEntryRow = Tcms.Tracker.Persistence.ReleasePackEntry;
using SuggestionRow = Tcms.Tracker.Persistence.IssueCaseSuggestion;

namespace Tcms.Tracker.Releases.Cases;

/// <summary>
/// What suggestions for one issue are made from (plan 047), and the statements over the test cases and proposals this module
/// does not own. Row-level security is the company. Ungated: the caller has passed the project gate.
/// </summary>
internal sealed class SuggestionMaterialReader(
    TcmsDbContext db,
    IssueCaseLinks links,
    ReleaseFacts facts,
    IProjectClassification classification,
    IPeopleDirectory people,
    ICompanyContext companyContext)
{
    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    /// <summary>The live cases of the project among <paramref name="keys"/>, by key, as suggesting them for the issue sees them.</summary>
    public async Task<IReadOnlyDictionary<string, CaseStanding>> StandingsAsync(
        Guid projectId,
        IReadOnlyCollection<string> keys,
        IReadOnlyCollection<Guid> linked,
        IReadOnlyDictionary<Guid, string> suggested,
        CancellationToken cancellationToken)
    {
        var wanted = keys.Distinct(StringComparer.Ordinal).ToArray();
        var rows = await db.Database.SqlQuery<KeyedCaseRow>(
            $"""
            SELECT c.id AS "Id", c.key AS "Key", c.lifecycle_status = 'DEPRECATED' AS "Deprecated"
              FROM test_case c
             WHERE c.project_id = {projectId}
               AND c.key = ANY({wanted})
               AND c.deleted_at IS NULL
            """).ToListAsync(cancellationToken);
        return rows.ToDictionary(
            row => row.Key,
            row => new CaseStanding(row.Id, row.Deprecated, linked.Contains(row.Id), suggested.GetValueOrDefault(row.Id)),
            StringComparer.Ordinal);
    }

    public async Task<CaseSuggestionMaterial> ReadAsync(IssueRow issue, CancellationToken cancellationToken)
    {
        var type = await db.Set<Persistence.IssueType>().AsNoTracking()
            .SingleAsync(row => row.Id == issue.TypeId, cancellationToken);
        var parent = issue.ParentId is { } parentId
            ? await db.LiveIssues().AsNoTracking().SingleOrDefaultAsync(row => row.Id == parentId, cancellationToken)
            : null;
        var tasks = await db.LiveIssues().AsNoTracking()
            .Where(task => task.ParentId == issue.Id)
            .OrderBy(task => task.KeySeq)
            .ToListAsync(cancellationToken);
        var (areaId, areaName) = await AreaAsync(issue, cancellationToken);
        var candidates = areaId is { } area ? await CandidatesAsync(issue.ProjectId, area, cancellationToken) : [];
        var linked = await links.LinkedIdsAsync(issue.Id, cancellationToken);
        var decided = await db.Set<SuggestionRow>().AsNoTracking()
            .Where(row => row.IssueId == issue.Id && row.Status != SuggestionRow.Pending)
            .Select(row => row.CaseId)
            .ToListAsync(cancellationToken);
        var known = await facts.CasesOfAsync(issue.ProjectId, [.. linked, .. decided], cancellationToken);

        return new CaseSuggestionMaterial(
            acceptanceCriteria: CriteriaOf(issue),
            areaId: areaId,
            areaName: areaName,
            candidates: candidates.Take(SuggestionRules.MaxCandidates).ToList(),
            candidatesTruncated: candidates.Count > SuggestionRules.MaxCandidates,
            comments: await CommentsAsync(issue.Id, cancellationToken),
            decided: KeysOf(decided, known),
            description: PackRules.Cut(issue.Description, PackRules.MaxMaterialDescription),
            key: issue.IssueKey,
            linked: KeysOf(linked, known),
            parent: parent is null
                ? null
                : new Parent2(
                    CriteriaOf(parent),
                    PackRules.Cut(parent.Description, PackRules.MaxMaterialDescription),
                    parent.IssueKey,
                    parent.Title),
            proposedTitles: await ProposedTitlesAsync(issue.Id, cancellationToken),
            sheet: await SheetAsync(issue.Id, cancellationToken),
            summary: issue.Summary,
            tasks: tasks
                .Select(task => new Tasks3(
                    PackRules.Cut(task.Description, PackRules.MaxMaterialDescription), task.IssueKey, task.Title))
                .ToList(),
            title: issue.Title,
            type: IssueCatalogue.Ref(type));
    }

    private static List<string> CriteriaOf(IssueRow issue) =>
        CriteriaColumn.Parse(issue.AcceptanceCriteria).Select(criterion => criterion.Text).ToList();

    private static List<string> KeysOf(IEnumerable<Guid> caseIds, IReadOnlyDictionary<Guid, CaseRef> live) =>
        caseIds.Where(live.ContainsKey).Select(id => live[id].Key).Order(StringComparer.Ordinal).ToList();

    /// <summary>The issue's area if it is still in the project's list; a retired one is no area.</summary>
    private async Task<(Guid? Id, string? Name)> AreaAsync(IssueRow issue, CancellationToken cancellationToken)
    {
        var lists = SortingLists.Of(await classification.VocabularyAsync(issue.ProjectId, cancellationToken));
        return lists.LiveArea(issue.AreaId) is { } area
            ? (area, lists.Areas.Single(value => value.Id == area).Name)
            : (null, null);
    }

    /// <summary>One more than the limit, so that a cut list says it was cut.</summary>
    private async Task<IReadOnlyList<Candidates>> CandidatesAsync(
        Guid projectId, Guid areaId, CancellationToken cancellationToken)
    {
        var rows = await db.Database.SqlQuery<CandidateRow>(
            $"""
            SELECT c.id AS "Id", c.key AS "Key", c.title AS "Title", c.objective AS "Objective", c.priority AS "Priority",
                   c.lifecycle_status AS "LifecycleStatus"
              FROM test_case c
             WHERE c.project_id = {projectId}
               AND c.deleted_at IS NULL
               AND c.lifecycle_status <> 'DEPRECATED'
               AND EXISTS (SELECT 1 FROM case_classification x WHERE x.case_id = c.id AND x.value_id = {areaId})
             ORDER BY c.updated_at DESC, c.key_seq DESC
             LIMIT {SuggestionRules.MaxCandidates + 1}
            """).ToListAsync(cancellationToken);
        var ids = rows.Select(row => row.Id).ToArray();
        var tags = (await db.Database.SqlQuery<CaseTagRow>(
                $"""
                SELECT t.case_id AS "CaseId", t.tag AS "Tag"
                  FROM case_tag t
                 WHERE t.case_id = ANY({ids})
                 ORDER BY t.case_id, t.tag
                """).ToListAsync(cancellationToken))
            .ToLookup(row => row.CaseId, row => row.Tag);
        return rows
            .Select(row => new Candidates(
                row.Key,
                ContractEnum.Parse<LifecycleStatus>(row.LifecycleStatus),
                row.Objective,
                ContractEnum.Parse<Priority>(row.Priority),
                [.. tags[row.Id]],
                row.Title))
            .ToList();
    }

    /// <summary>The newest comments, the oldest of them first, each cut.</summary>
    private async Task<IReadOnlyList<Comments2>> CommentsAsync(Guid issueId, CancellationToken cancellationToken)
    {
        var newest = await db.Set<CommentRow>().AsNoTracking()
            .Where(comment => comment.IssueId == issueId)
            .OrderByDescending(comment => comment.CreatedAt).ThenByDescending(comment => comment.Id)
            .Take(PackRules.MaxMaterialComments)
            .ToListAsync(cancellationToken);
        var authors = await people.ResolveAsync(
            CompanyId, newest.Select(comment => comment.CreatedBy).OfType<Guid>().ToHashSet(), cancellationToken);
        return newest
            .AsEnumerable()
            .Reverse()
            .Select(comment => new Comments2(
                Instant.Of(comment.CreatedAt),
                comment.CreatedBy is { } author ? authors.GetValueOrDefault(author) : null,
                PackRules.Cut(comment.Body, PackRules.MaxMaterialCommentText)))
            .ToList();
    }

    /// <summary>The issue's entry written last, in whichever release; null when none was written.</summary>
    private async Task<Sheet?> SheetAsync(Guid issueId, CancellationToken cancellationToken) =>
        await db.Set<ReleasePackEntryRow>().AsNoTracking()
            .Where(entry => entry.IssueId == issueId)
            .OrderByDescending(entry => entry.WrittenAt).ThenByDescending(entry => entry.Id)
            .FirstOrDefaultAsync(cancellationToken) is { } newest
            ? new Sheet(newest.Body, QuestionsColumn.Parse(newest.Questions))
            : null;

    private async Task<IReadOnlyList<string>> ProposedTitlesAsync(Guid issueId, CancellationToken cancellationToken) =>
        await db.Database.SqlQuery<string>(
            $"""
            SELECT p.title AS "Value"
              FROM ai_proposal p
             WHERE p.issue_id = {issueId}
               AND p.status IN ('PENDING', 'REJECTED')
             ORDER BY p.created_at, p.id
            """).ToListAsync(cancellationToken);

    private sealed record KeyedCaseRow(Guid Id, string Key, bool Deprecated);

    private sealed record CandidateRow(
        Guid Id, string Key, string Title, string? Objective, string Priority, string LifecycleStatus);

    private sealed record CaseTagRow(Guid CaseId, string Tag);
}

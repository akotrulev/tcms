using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Attachments;
using Tcms.Tracker.DocLinks;
using Tcms.Tracker.Issues;
using Tcms.Tracker.Releases.Findings;
using Tcms.Tracker.Releases.Runbooks;
using Tcms.Tracker.Releases.Runs;
using CommentRow = Tcms.Tracker.Persistence.IssueComment;
using CommentView = Tcms.Http.Contract.Comments;
using DocLinkRow = Tcms.Tracker.Persistence.IssueDocLink;
using DocLinkView = Tcms.Http.Contract.IssueDocLink;
using IssueRow = Tcms.Tracker.Persistence.Issue;
using ReleaseCheckRow = Tcms.Tracker.Persistence.ReleaseCheck;
using ReleaseRow = Tcms.Tracker.Persistence.Release;
using StackRow = Tcms.Tracker.Persistence.Stack;

namespace Tcms.Tracker.Releases.Packs;

/// <summary>
/// What a part's entries are written from (plan 044), in a fixed number of queries whatever the part's size. Ungated: the
/// caller has passed the project gate.
/// </summary>
internal sealed class PackMaterialReader(
    TcmsDbContext db,
    IssueFiles files,
    CheckFiles checkFiles,
    RunbookReader runbooks,
    IPeopleDirectory people,
    ICompanyContext companyContext)
{
    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    /// <summary>What each of the issues' material is read from and versioned by, by issue.</summary>
    public async Task<IReadOnlyDictionary<Guid, IssueSources>> SourcesAsync(
        IReadOnlyCollection<IssueRow> issues, CancellationToken cancellationToken)
    {
        if (issues.Count == 0)
        {
            return new Dictionary<Guid, IssueSources>();
        }

        var ids = issues.Select(issue => issue.Id).ToList();
        var comments = (await db.Set<CommentRow>().AsNoTracking()
                .Where(comment => ids.Contains(comment.IssueId))
                .OrderBy(comment => comment.CreatedAt).ThenBy(comment => comment.Id)
                .ToListAsync(cancellationToken))
            .ToLookup(comment => comment.IssueId);
        var tasks = (await db.LiveIssues().AsNoTracking()
                .Where(task => task.ParentId != null && ids.Contains(task.ParentId.Value))
                .OrderBy(task => task.KeySeq)
                .ToListAsync(cancellationToken))
            .ToLookup(task => task.ParentId.GetValueOrDefault());
        var links = (await db.Set<DocLinkRow>().AsNoTracking()
                .Where(link => ids.Contains(link.IssueId))
                .OrderBy(link => link.TargetKind).ThenBy(link => link.PageKey).ThenBy(link => link.Id)
                .ToListAsync(cancellationToken))
            .ToLookup(link => link.IssueId);
        var verdicts = (await db.Set<ReleaseCheckRow>().AsNoTracking()
                .Where(check => check.IssueId != null && ids.Contains(check.IssueId.Value))
                .OrderByDescending(check => check.Id)
                .ToListAsync(cancellationToken))
            .ToLookup(check => check.IssueId.GetValueOrDefault());
        return issues.ToDictionary(
            issue => issue.Id,
            issue => new IssueSources(
                issue, [.. comments[issue.Id]], [.. tasks[issue.Id]], [.. links[issue.Id]], [.. verdicts[issue.Id]]));
    }

    /// <summary>The material of the part's issues, in the release page's order.</summary>
    public async Task<PackMaterial> ReadAsync(ReleaseRow release, PackPart part, CancellationToken cancellationToken)
    {
        var rows = await db.PackIssueRowsAsync(release, part.Issues, cancellationToken);
        var sources = await SourcesAsync(rows.Values.ToList(), cancellationToken);
        var entries = await db.PackEntriesAsync(release.Id, rows.Values, cancellationToken);
        var parents = await ParentsAsync(rows.Values, cancellationToken);
        var names = await files.NamesOfAsync(sources.Keys.ToList(), cancellationToken);
        var shown = sources.ToDictionary(
            source => source.Key, source => source.Value.Verdicts.Take(PackRules.MaxMaterialVerdicts).ToList());
        var summaries = await SummariesAsync(shown.Values.SelectMany(checks => checks).ToList(), cancellationToken);
        var authors = await people.ResolveAsync(
            CompanyId,
            sources.Values.SelectMany(source => source.Comments.Select(comment => comment.CreatedBy))
                .OfType<Guid>()
                .ToHashSet(),
            cancellationToken);
        var runbook = await runbooks.ExcerptAsync(release.ProjectId, part.Area.AreaId, release.StackId, cancellationToken);
        return new PackMaterial(part.Issues
            .Select(listed =>
            {
                var issue = rows[listed.Key];
                var source = sources[issue.Id];
                var entry = entries.GetValueOrDefault(issue.Id);
                return new PackIssueMaterial(
                    acceptanceCriteria: CriteriaOf(issue),
                    comments: CommentsOf(source.Comments, authors),
                    description: PackRules.Cut(issue.Description, PackRules.MaxMaterialDescription),
                    files: [.. names[issue.Id]],
                    key: issue.IssueKey,
                    materialVersion: source.Version(),
                    needs: listed.Needs,
                    noScreen: entry?.NoScreen ?? false,
                    parent: issue.ParentId is { } parentId && parents.GetValueOrDefault(parentId) is { } parent
                        ? ParentOf(parent)
                        : null,
                    specs: SpecsOf(source.Links.Select(DocLinkService.View)),
                    stackName: part.Contents.StackName,
                    summary: issue.Summary,
                    tasks: source.Tasks
                        .Select(task => new Tasks2(
                            PackRules.Cut(task.Description, PackRules.MaxMaterialDescription), task.IssueKey, task.Title))
                        .ToList(),
                    title: issue.Title,
                    type: listed.Type,
                    verdicts: shown[issue.Id].Select(check => summaries[check.Id]).ToList(),
                    write: PackRules.ShouldWrite(entry is not null, entry?.RedraftRequestedAt is not null));
            })
            .ToList(),
            runbook: runbook);
    }

    /// <summary>The newest comments, the oldest of them first, each cut.</summary>
    internal static IReadOnlyList<CommentView> CommentsOf(
        IReadOnlyList<CommentRow> oldestFirst, IReadOnlyDictionary<Guid, UserRef> authors) =>
        oldestFirst
            .TakeLast(PackRules.MaxMaterialComments)
            .Select(comment => new CommentView(
                Instant.Of(comment.CreatedAt),
                comment.CreatedBy is { } author ? authors.GetValueOrDefault(author) : null,
                PackRules.Cut(comment.Body, PackRules.MaxMaterialCommentText)))
            .ToList();

    /// <summary>The linked pages with their excerpts and the addresses outside the product, which are named and not read.</summary>
    internal static IReadOnlyList<Specs> SpecsOf(IEnumerable<DocLinkView> links) =>
        links
            .Where(link => PackRules.IsNamedInMaterial(link.TargetKind, link.ExternalUrl))
            .Take(PackRules.MaxMaterialSpecs)
            .Select(link => new Specs(
                PackRules.Cut(link.BlockExcerpt, PackRules.MaxMaterialExcerpt),
                link.PageKey,
                link.PageTitle ?? link.ExternalUrl!,
                link.ExternalUrl))
            .ToList();

    private static List<string> CriteriaOf(IssueRow issue) =>
        CriteriaColumn.Parse(issue.AcceptanceCriteria).Select(criterion => criterion.Text).ToList();

    private static Parent ParentOf(IssueRow parent) =>
        new(
            CriteriaOf(parent),
            PackRules.Cut(parent.Description, PackRules.MaxMaterialDescription),
            parent.IssueKey,
            parent.Title);

    private async Task<IReadOnlyDictionary<Guid, IssueRow>> ParentsAsync(
        IEnumerable<IssueRow> issues, CancellationToken cancellationToken)
    {
        var wanted = issues.Select(issue => issue.ParentId).OfType<Guid>().Distinct().ToList();
        return await db.LiveIssues().AsNoTracking()
            .Where(parent => wanted.Contains(parent.Id))
            .ToDictionaryAsync(parent => parent.Id, cancellationToken);
    }

    /// <summary>Each verdict with the release, stack, person and file count it names, by id.</summary>
    private async Task<IReadOnlyDictionary<Guid, TestVerdictSummary>> SummariesAsync(
        IReadOnlyList<ReleaseCheckRow> checks, CancellationToken cancellationToken)
    {
        if (checks.Count == 0)
        {
            return new Dictionary<Guid, TestVerdictSummary>();
        }

        var releaseIds = checks.Select(check => check.ReleaseId).Distinct().ToList();
        var releases = await db.Set<ReleaseRow>().AsNoTracking()
            .Where(release => releaseIds.Contains(release.Id))
            .Join(
                db.Set<StackRow>(), release => release.StackId, stack => stack.Id,
                (release, stack) => new { Release = release, StackName = stack.Name })
            .ToDictionaryAsync(row => row.Release.Id, cancellationToken);
        var attached = await checkFiles.OfChecksAsync(checks.Select(check => check.Id).ToList(), cancellationToken);
        var everyone = await people.ResolveAsync(
            CompanyId, checks.Select(check => check.CreatedBy).ToHashSet(), cancellationToken);
        var runNumbers = await db.RunNumbersAsync(
            checks.Select(check => check.RunId).OfType<Guid>().Distinct().ToList(), cancellationToken);
        var findingNumbers = await db.FindingNumbersAsync(
            checks.Select(check => check.FindingId).OfType<Guid>().Distinct().ToList(), cancellationToken);
        return checks.ToDictionary(
            check => check.Id,
            check => ReleaseContentsReader.SummaryOf(
                check, releases[check.ReleaseId].Release, releases[check.ReleaseId].StackName, attached[check.Id].Count(),
                check.RunId is { } run ? runNumbers[run] : null,
                check.FindingId is { } finding ? findingNumbers[finding] : null, everyone));
    }
}

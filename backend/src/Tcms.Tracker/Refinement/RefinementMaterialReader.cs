using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Issues;
using Tcms.Tracker.Releases.Packs;
using CommentRow = Tcms.Tracker.Persistence.IssueComment;
using DocLinkRow = Tcms.Tracker.Persistence.IssueDocLink;
using IssueRow = Tcms.Tracker.Persistence.Issue;
using StackRow = Tcms.Tracker.Persistence.Stack;

namespace Tcms.Tracker.Refinement;

/// <summary>
/// What a proposal is written from (plan 048): the issue as it now is and what earlier rounds came to, its long texts cut.
/// Ungated: the caller has passed the project gate.
/// </summary>
internal sealed class RefinementMaterialReader(TcmsDbContext db, IPeopleDirectory people, ICompanyContext companyContext)
{
    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public async Task<RefinementMaterial> ReadAsync(RefinementSubject subject, CancellationToken cancellationToken)
    {
        var issue = subject.Issue;
        var stacks = await db.RefinementStacksAsync(issue.ProjectId, cancellationToken);
        var items = await db.RefinementItemsAsync(issue.Id, cancellationToken);
        return new RefinementMaterial(
            accepted: TitlesOf(RefinementItemStatus.ACCEPTED),
            allowedTypes: subject.ChildTypes().Select(type => new RefinementAllowedType(type.Name, type.NeedsStack)).ToList(),
            children: await ChildrenAsync(subject, cancellationToken),
            comments: await CommentsAsync(issue.Id, cancellationToken),
            criteria: CriteriaColumn.Parse(issue.AcceptanceCriteria).Select(criterion => criterion.Text).ToList(),
            description: Cut(issue.Description),
            key: issue.IssueKey,
            level: IssueCatalogue.LevelOf(subject.Type),
            pages: await PagesAsync(issue.Id, cancellationToken),
            parent: await ParentAsync(issue, cancellationToken),
            rejected: TitlesOf(RefinementItemStatus.REJECTED),
            stacks: stacks.Select(stack => stack.Name).ToList(),
            title: issue.Title,
            typeName: subject.Type.Name,
            waiting: TitlesOf(RefinementItemStatus.PENDING));

        List<string> TitlesOf(RefinementItemStatus status) =>
            items.Where(item => item.Status == status.ToString()).Select(item => item.Title).ToList();
    }

    private static string? Cut(string? description) => PackRules.Cut(description, RefinementRules.MaxMaterialDescription);

    /// <summary>The newest comments, the oldest of them first, each cut.</summary>
    private async Task<IReadOnlyList<RefinementMaterialComment>> CommentsAsync(Guid issueId, CancellationToken cancellationToken)
    {
        var newest = await db.Set<CommentRow>().AsNoTracking()
            .Where(comment => comment.IssueId == issueId)
            .OrderByDescending(comment => comment.CreatedAt).ThenByDescending(comment => comment.Id)
            .Take(RefinementRules.MaxMaterialComments)
            .ToListAsync(cancellationToken);
        var authors = await people.ResolveAsync(
            CompanyId, newest.Select(comment => comment.CreatedBy).OfType<Guid>().ToHashSet(), cancellationToken);
        return newest
            .AsEnumerable()
            .Reverse()
            .Select(comment => new RefinementMaterialComment(
                at: Instant.Of(comment.CreatedAt),
                author: comment.CreatedBy is { } author ? authors.GetValueOrDefault(author) : null,
                body: PackRules.Cut(comment.Body, RefinementRules.MaxMaterialCommentText)))
            .ToList();
    }

    private async Task<IReadOnlyList<RefinementMaterialChild>> ChildrenAsync(
        RefinementSubject subject, CancellationToken cancellationToken)
    {
        var children = await db.LiveChildrenAsync(subject.Issue.Id, cancellationToken);
        var wanted = children.Select(child => child.StackId).OfType<Guid>().Distinct().ToList();
        var stacks = await db.Set<StackRow>().AsNoTracking()
            .Where(stack => wanted.Contains(stack.Id))
            .ToDictionaryAsync(stack => stack.Id, stack => stack.Name, cancellationToken);
        return children
            .Select(child => new RefinementMaterialChild(
                key: child.IssueKey,
                stackName: child.StackId is { } stackId ? stacks.GetValueOrDefault(stackId) : null,
                status: subject.Catalogue.Statuses[child.StatusId].Name,
                title: child.Title,
                typeName: subject.Catalogue.Types[child.TypeId].Name))
            .ToList();
    }

    private async Task<RefinementMaterialParent?> ParentAsync(IssueRow issue, CancellationToken cancellationToken) =>
        issue.ParentId is { } parentId
        && await db.LiveIssues().AsNoTracking().SingleOrDefaultAsync(row => row.Id == parentId, cancellationToken) is { } parent
            ? new RefinementMaterialParent(Cut(parent.Description), parent.IssueKey, parent.Title)
            : null;

    /// <summary>The documentation pages the issue links, one row each however many of a page's blocks are linked.</summary>
    private async Task<IReadOnlyList<RefinementMaterialPage>> PagesAsync(Guid issueId, CancellationToken cancellationToken)
    {
        var block = nameof(IssueDocLinkTargetKind.DOC_BLOCK);
        var links = await db.Set<DocLinkRow>().AsNoTracking()
            .Where(link => link.IssueId == issueId && link.TargetKind == block && link.PageId != null)
            .OrderBy(link => link.PageKey).ThenBy(link => link.Id)
            .ToListAsync(cancellationToken);
        return links
            .DistinctBy(link => link.PageId)
            .Select(link => new RefinementMaterialPage(link.PageId.GetValueOrDefault(), link.PageTitle ?? string.Empty))
            .ToList();
    }
}

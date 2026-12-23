using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Issues;
using IssueRow = Tcms.Tracker.Persistence.Issue;
using ItemRow = Tcms.Tracker.Persistence.RefinementItem;
using ProposalRow = Tcms.Tracker.Persistence.RefinementProposal;
using RefinementView = Tcms.Http.Contract.Refinement;
using StackRow = Tcms.Tracker.Persistence.Stack;

namespace Tcms.Tracker.Refinement;

/// <summary>An issue's refinement as it now stands. Ungated: the caller has passed the project gate.</summary>
internal sealed class RefinementViews(TcmsDbContext db, IPeopleDirectory people, ICompanyContext companyContext)
{
    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public async Task<RefinementView> OfAsync(RefinementSubject subject, CancellationToken cancellationToken)
    {
        var issueId = subject.Issue.Id;
        var latest = await db.Set<ProposalRow>().AsNoTracking()
            .Where(proposal => proposal.IssueId == issueId)
            .OrderByDescending(proposal => proposal.Round)
            .FirstOrDefaultAsync(cancellationToken);
        var items = await db.RefinementItemsAsync(issueId, cancellationToken);
        var waiting = items.Where(item => item.Status == nameof(RefinementItemStatus.PENDING)).ToList();
        var children = (await db.LiveChildrenAsync(issueId, cancellationToken))
            .ToDictionary(child => child.IssueKey, StringComparer.Ordinal);
        var stacks = await StacksAsync(waiting, cancellationToken);
        var byId = items.ToDictionary(item => item.Id);
        var rejected = items.Where(item => item.Status == nameof(RefinementItemStatus.REJECTED))
            .Select(item => item.Title)
            .ToList();
        return new RefinementView(
            acceptedCount: items.Count(item => item.Status == nameof(RefinementItemStatus.ACCEPTED)),
            blockedBy: subject.Refusal?.Why,
            latest: latest is null ? null : await RoundAsync(latest, cancellationToken),
            refinable: subject.Refusal is null,
            rejected: rejected,
            rejectedCount: rejected.Count,
            waiting: waiting.Select(item => Item(item, subject.Catalogue, stacks, byId, children)).ToList());
    }

    private async Task<RefinementRound> RoundAsync(ProposalRow proposal, CancellationToken cancellationToken)
    {
        var authors = await people.ResolveAsync(CompanyId, [proposal.CreatedBy], cancellationToken);
        return new RefinementRound(
            byAssistant: proposal.CreatedTokenId is not null,
            createdAt: Instant.Of(proposal.CreatedAt),
            createdBy: authors.GetValueOrDefault(proposal.CreatedBy),
            proposalId: proposal.Id,
            questions: RefinementColumns.Texts(proposal.Questions),
            round: proposal.Round,
            summary: proposal.Summary);
    }

    private static Http.Contract.RefinementItem Item(
        ItemRow item,
        IssueCatalogue catalogue,
        IReadOnlyDictionary<Guid, StackRef> stacks,
        IReadOnlyDictionary<Guid, ItemRow> items,
        IReadOnlyDictionary<string, IssueRow> children) =>
        new(
            criteria: RefinementColumns.Texts(item.Criteria),
            description: item.Description,
            id: item.Id,
            kind: ContractEnum.Parse<RefinementItemKind>(item.Kind),
            needs: RefinementColumns.Needs(item.Needs)
                .Select(need => Need(need, items, children))
                .OfType<RefinementNeed>()
                .ToList(),
            stack: item.StackId is { } stackId ? stacks.GetValueOrDefault(stackId) : null,
            title: item.Title,
            type: item.TypeId is { } typeId ? IssueCatalogue.Ref(catalogue.Types[typeId]) : null);

    /// <summary>Null for a need that no longer says anything: its item was rejected or replaced, or its child is gone.</summary>
    private static RefinementNeed? Need(
        StoredNeed need, IReadOnlyDictionary<Guid, ItemRow> items, IReadOnlyDictionary<string, IssueRow> children)
    {
        if (need.ItemId is { } itemId)
        {
            return items.GetValueOrDefault(itemId) is { } item
                && RefinementRules.StillStands(Enum.Parse<RefinementItemStatus>(item.Status))
                    ? new RefinementNeed(null, itemId, item.Title)
                    : null;
        }

        return need.IssueKey is { } key && children.GetValueOrDefault(key) is { } child
            ? new RefinementNeed(key, null, child.Title)
            : null;
    }

    private async Task<IReadOnlyDictionary<Guid, StackRef>> StacksAsync(
        IReadOnlyList<ItemRow> items, CancellationToken cancellationToken)
    {
        var wanted = items.Select(item => item.StackId).OfType<Guid>().Distinct().ToList();
        return await db.Set<StackRow>().AsNoTracking()
            .Where(stack => wanted.Contains(stack.Id))
            .ToDictionaryAsync(stack => stack.Id, stack => new StackRef(stack.Id, stack.Name), cancellationToken);
    }
}

using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Issues;
using IssueRow = Tcms.Tracker.Persistence.Issue;
using IssueTypeEntity = Tcms.Tracker.Persistence.IssueType;
using ItemRow = Tcms.Tracker.Persistence.RefinementItem;
using ProposalRow = Tcms.Tracker.Persistence.RefinementProposal;
using StackRow = Tcms.Tracker.Persistence.Stack;

namespace Tcms.Tracker.Refinement;

/// <summary>The refined issue, with what decides whether it can be refined and what its children may be. Ungated.</summary>
/// <param name="Refusal">What a write is answered when nothing can be asked, filed or accepted, or null when it can.</param>
internal sealed record RefinementSubject(IssueRow Issue, IssueCatalogue Catalogue, RefinementReply.Blocked? Refusal)
{
    public IssueTypeEntity Type => Catalogue.Types[Issue.TypeId];

    public static async Task<RefinementSubject> LoadAsync(TcmsDbContext db, IssueRow issue, CancellationToken cancellationToken)
    {
        var catalogue = await IssueCatalogue.LoadAsync(db, [issue.ProjectId], cancellationToken);
        var release = await db.ReleaseSlotAsync(issue.ReleaseId, cancellationToken);
        var blocker = RefinementRules.Blocker(
            catalogue.Types[issue.TypeId].NeedsRefinement,
            IssueCatalogue.KindOf(catalogue.Statuses[issue.StatusId]) == IssueStatusKind.DONE,
            IssueReleaseRules.IsFrozen(release));
        return new RefinementSubject(
            issue, catalogue, blocker is { } why ? new RefinementReply.Blocked(why, Detail(why, issue.IssueKey, release)) : null);
    }

    private static string Detail(RefinementBlocker why, string key, ReleaseSlot? release) => why switch
    {
        RefinementBlocker.NOT_REFINABLE => $"{key} is of a type that is not refined. Ask on an epic or a story.",
        RefinementBlocker.DONE =>
            $"{key} is done, so nothing new is proposed or accepted for it. What still waits can be rejected.",
        _ => $"{key} is in release {release?.Version}, which is {(release?.Status == ReleaseStatus.CUT ? "cut" : "closed")}, "
            + "so nothing new is proposed or accepted for it. What still waits can be rejected.",
    };

    /// <summary>The types a proposed child may have, in the project's own order.</summary>
    public IReadOnlyList<ChildType> ChildTypes()
    {
        var refined = IssueCatalogue.LevelOf(Type);
        return Catalogue.Types.Values
            .OrderBy(type => type.Position).ThenBy(type => type.Id)
            .Select(type => (
                Type: type,
                NeedsStack: RefinementRules.ChildNeedsStack(refined, IssueCatalogue.LevelOf(type), type.NeedsRefinement)))
            .Where(child => child.NeedsStack is not null)
            .Select(child => new ChildType(child.Type.Id, child.Type.Name, child.NeedsStack.GetValueOrDefault()))
            .ToList();
    }
}

/// <summary>The reads the refinement services share.</summary>
internal static class RefinementQueries
{
    /// <summary>The project's stacks that are not archived, in its own order.</summary>
    public static async Task<IReadOnlyList<ActiveStack>> RefinementStacksAsync(
        this TcmsDbContext db, Guid projectId, CancellationToken cancellationToken) =>
        await db.Set<StackRow>().AsNoTracking()
            .Where(stack => stack.ProjectId == projectId && stack.ArchivedAt == null)
            .OrderBy(stack => stack.Position).ThenBy(stack => stack.Id)
            .Select(stack => new ActiveStack(stack.Id, stack.Name))
            .ToListAsync(cancellationToken);

    /// <summary>The issue's live children, oldest key first.</summary>
    public static async Task<IReadOnlyList<IssueRow>> LiveChildrenAsync(
        this TcmsDbContext db, Guid issueId, CancellationToken cancellationToken) =>
        await db.LiveIssues().AsNoTracking()
            .Where(child => child.ParentId == issueId)
            .OrderBy(child => child.KeySeq)
            .ToListAsync(cancellationToken);

    /// <summary>Every item ever proposed for the issue, by round and then by place in it.</summary>
    public static async Task<IReadOnlyList<ItemRow>> RefinementItemsAsync(
        this TcmsDbContext db, Guid issueId, CancellationToken cancellationToken) =>
        await (
                from item in db.Set<ItemRow>().AsNoTracking()
                join proposal in db.Set<ProposalRow>() on item.ProposalId equals proposal.Id
                where item.IssueId == issueId
                orderby proposal.Round, item.Position
                select item)
            .ToListAsync(cancellationToken);
}

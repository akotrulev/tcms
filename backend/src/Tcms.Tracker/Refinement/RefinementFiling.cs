using Tcms.Http.Contract;

namespace Tcms.Tracker.Refinement;

/// <summary>Where a proposed item stands; <c>refinement_item.status</c> holds the name.</summary>
internal enum RefinementItemStatus
{
    PENDING,
    ACCEPTED,
    REJECTED,
    SUPERSEDED,
}

/// <summary>A filing as read: every text trimmed, no blank left.</summary>
internal sealed record FilingContent(
    string? Summary,
    IReadOnlyList<string> Questions,
    IReadOnlyList<string> Criteria,
    IReadOnlyList<FiledIssue> Issues);

internal sealed record FiledIssue(
    string? Ref,
    string TypeName,
    string Title,
    string? Description,
    string? StackName,
    IReadOnlyList<string> Criteria,
    IReadOnlyList<string> Needs);

/// <summary>A type a proposed child may have.</summary>
internal sealed record ChildType(Guid Id, string Name, bool NeedsStack);

internal sealed record ActiveStack(Guid Id, string Name);

/// <summary>A live child of the refined issue.</summary>
internal sealed record LiveChild(string Key, string Title, Guid? StackId);

/// <summary>A text a person rejected for this issue.</summary>
internal sealed record RejectedText(RefinementItemKind Kind, string Title);

/// <summary>What a filing is judged against.</summary>
internal sealed record FilingFacts(
    IReadOnlyList<ChildType> Types,
    IReadOnlyList<ActiveStack> Stacks,
    IReadOnlyList<string> Criteria,
    IReadOnlyList<LiveChild> Children,
    IReadOnlyList<RejectedText> Rejected);

/// <summary>One need of a planned item: exactly one of the other item's place in the plan and a child's key.</summary>
internal sealed record PlannedNeed(int? Item, string? IssueKey);

internal sealed record PlannedItem(
    RefinementItemKind Kind,
    string Title,
    string? Description,
    Guid? TypeId,
    Guid? StackId,
    IReadOnlyList<string> Criteria,
    IReadOnlyList<PlannedNeed> Needs);

/// <summary>What a filing comes to.</summary>
internal sealed record FilingPlan(
    string? Summary,
    IReadOnlyList<string> Questions,
    IReadOnlyList<PlannedItem> Items,
    IReadOnlyList<RefinementOutcomeItem> Outcomes)
{
    /// <summary>A new item replaces everything that still waits; questions alone keep it.</summary>
    public bool Supersedes => Items.Count > 0;

    /// <summary>A filing that adds and asks nothing is no round.</summary>
    public bool Stores => Items.Count > 0 || Questions.Count > 0;
}

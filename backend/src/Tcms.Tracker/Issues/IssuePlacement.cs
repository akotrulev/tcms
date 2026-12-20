using Tcms.Http.Contract;
using IssueRow = Tcms.Tracker.Persistence.Issue;

namespace Tcms.Tracker.Issues;

/// <summary>Where an issue sits: its stack, the release it targets and whether its work is in that release.</summary>
internal sealed record IssuePlacement(Guid? StackId, Guid? ReleaseId, bool Included)
{
    public static IssuePlacement None { get; } = new(null, null, false);

    public static IssuePlacement Of(IssueRow issue)
    {
        ArgumentNullException.ThrowIfNull(issue);
        return new IssuePlacement(issue.StackId, issue.ReleaseId, issue.ReleaseIncludedAt is not null);
    }
}

/// <summary>A release as the placement rules need it: whose it is and how far along.</summary>
internal sealed record ReleaseSlot(Guid Id, Guid StackId, string Version, ReleaseStatus Status);

/// <summary>A stack as the placement rules need it: whether it is archived and its one open release, if any.</summary>
internal sealed record StackFacts(Guid Id, string Name, bool Archived, ReleaseSlot? OpenRelease);

/// <summary>What a request said about the stack: nothing, <c>null</c> (clear) or an id.</summary>
internal readonly record struct StackChoice(bool Sent, Guid? Id)
{
    public static StackChoice Unsaid => default;

    public static StackChoice Clear => new(true, null);

    public static StackChoice Set(Guid id) => new(true, id);
}

/// <summary>What the placement rules decided: a named refusal, or where the issue now sits.</summary>
internal abstract record PlacementDecision
{
    private PlacementDecision()
    {
    }

    public sealed record Refused(string Type, string Detail) : PlacementDecision;

    public sealed record Placed(IssuePlacement Next) : PlacementDecision;
}

/// <summary>What deciding a placement came to: a failure to answer with, else where the issue goes and the stack's facts that decided it.</summary>
internal readonly record struct PlacementResult(IssueWrite? Refusal, IssuePlacement Placement, StackFacts? Stack);

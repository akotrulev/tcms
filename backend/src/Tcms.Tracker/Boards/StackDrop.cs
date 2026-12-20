using Tcms.Tracker.Issues;

namespace Tcms.Tracker.Boards;

/// <summary>
/// What a <c>stackId</c> on a card dropped into the <c>DONE</c>-role column means for the issue (plan 037, spec "POST
/// /boards/{boardId}/cards/{key}/move"). It names the stack of an issue that has none; an issue that has one keeps it, and a
/// different id is refused rather than moved. Pure: the caller reads the stack and decides only for a move that enters the role.
/// </summary>
internal abstract record StackDrop
{
    private StackDrop()
    {
    }

    /// <summary>Nothing to apply: an epic carries no stack, and the issue's own stack named again is no instruction.</summary>
    public sealed record Ignored : StackDrop;

    /// <summary>No such stack in this project: the form's <c>stackId</c>, never a 404, and nothing of another project's is read.</summary>
    public sealed record Unknown : StackDrop;

    public sealed record Refused(string Type, string Detail) : StackDrop;

    /// <summary>The issue takes the stack: <paramref name="Placement"/> is its placement with the stack set, before the release effect.</summary>
    public sealed record Use(IssuePlacement Placement, StackFacts Stack) : StackDrop;

    /// <param name="requested">Facts of the stack named, or null when the project has no such stack.</param>
    public static StackDrop Decide(bool isEpic, IssuePlacement current, StackFacts? requested)
    {
        ArgumentNullException.ThrowIfNull(current);
        if (isEpic)
        {
            return new Ignored();
        }

        if (requested is null)
        {
            return new Unknown();
        }

        if (current.StackId == requested.Id)
        {
            return new Ignored();
        }

        if (current.StackId is not null)
        {
            return new Refused(IssueReleaseRules.ReleaseWrongStack, ReleaseRefusals.WrongStackDetail);
        }

        return requested.Archived
            ? new Refused(IssueReleaseRules.StackArchived, ReleaseRefusals.ArchivedDetail)
            : new Use(current with { StackId = requested.Id }, requested);
    }
}

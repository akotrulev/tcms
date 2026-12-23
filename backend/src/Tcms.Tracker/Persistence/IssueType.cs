using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in IssueType.Behaviour.cs.
namespace Tcms.Tracker.Persistence;

public sealed partial class IssueType : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private IssueType()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ProjectId { get; private set; }

    public string Name { get; private set; }

    /// <summary>
    /// EPIC, STORY or TASK. THE DEPTH RULE IS ABOUT THIS COLUMN AND NEVER ABOUT name: a type may only parent to a type one level above it. Story, Bug and Spike all sit at STORY, so a fourth story-level type is a row rather than a migration (scope §4). D29 is why a type NAMED Task also sits at STORY — a one-person company managing its own product should not need an Epic and a Story before &quot;a thing to do&quot;, and orphan TASK-level issues stay refused.
    /// </summary>
    public string Level { get; private set; }

    /// <summary>
    /// FALSE for Spike and for every EPIC-level type. A spike is a time-boxed investigation that produces knowledge, not shippable work, so counting it would let an epic read 40% done having shipped nothing (D8). It still consumes hours and so still counts toward budget burn — the two numbers answer different questions and are ALLOWED TO DISAGREE.
    /// </summary>
    public bool CountsTowardCompletion { get; private set; }

    /// <summary>
    /// E, S, T, B or ? — what the type-icon chip renders. Stored rather than derived from the name, because a renamed type keeps its icon and a fifth type chooses one.
    /// </summary>
    public string IconCode { get; private set; }

    public int Position { get; private set; }

    /// <summary>
    /// True for a type whose issues are refined before they are built (Epic, Story in the seed): a new issue of it starts in the first status by position and is listed on the REFINEMENT board.
    /// </summary>
    public bool NeedsRefinement { get; private set; }

    /// <summary>
    /// True for the type that records a defect (Bug in the seed): what logging a finding creates, and what can be returned by one.
    /// </summary>
    public bool IsDefect { get; private set; }
}

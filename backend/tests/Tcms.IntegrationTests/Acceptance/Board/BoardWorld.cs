namespace Tcms.IntegrationTests.Acceptance.Board;

/// <summary>A seeded person or credential: who it is and the bearer it sends (a session, or an assistant's or CI job's secret).</summary>
public sealed record BoardActor(Guid Id, string Token);

/// <summary>A stack of a project and the id of its one open release.</summary>
public sealed record BoardStack(Guid Id, Guid OpenRelease);

/// <summary>What a project's stacks look like, after TD2's setup: <c>Yard</c>, <c>Solo</c>, <c>Bare</c> and <c>Cold</c>.</summary>
public enum ProjectShape
{
    /// <summary>Main archived; Backend (open <c>1.1.0</c>) and Frontend (open <c>2.0.0</c>): two active stacks.</summary>
    Yard,

    /// <summary>Main alone, open <c>1.0.0</c>: one active stack.</summary>
    Solo,

    /// <summary>Main archived and nothing else: no active stack.</summary>
    Bare,

    /// <summary>Main archived; Backend with a cut <c>1.0.0</c> and an open <c>1.1.0</c>; Shipped with a closed <c>3.0.0</c> and an open <c>3.1.0</c>.</summary>
    Cold,
}

/// <summary>A project of the world: its id, display-key prefix, the stacks it holds by name and (for Cold) the cut and closed releases.</summary>
public sealed record BoardProject(
    Guid Id, string KeyPrefix, IReadOnlyDictionary<string, BoardStack> Stacks, Guid? CutRelease, Guid? ClosedRelease)
{
    public BoardStack Backend => Stacks["Backend"];

    public BoardStack Frontend => Stacks["Frontend"];

    public BoardStack Main => Stacks["Main"];
}

/// <summary>
/// Acme, the project <see cref="Yard"/> (TD2's Yard: two active stacks), and Umbra, another company with a project and an issue of its
/// own. <c>Manager</c> and <c>Member</c> hold their role on every project <c>BoardStage.ProjectAsync</c> makes; <c>Peer</c> is a second
/// Member; <c>Ci</c> is an Automation Service credential on Yard; <c>NoGrant</c> belongs to Acme and no project; <c>Outsider</c> manages
/// Umbra's project. <c>UmbraIssue</c> is an issue of Umbra's project, <c>UmbraBoard</c> its first board and <c>UmbraStack</c> its Main.
/// </summary>
public sealed record BoardWorld(
    Guid Company,
    Guid UmbraCompany,
    Guid UmbraProject,
    string UmbraIssue,
    Guid UmbraBoard,
    Guid UmbraStack,
    BoardProject Yard,
    BoardActor Manager,
    BoardActor Member,
    BoardActor Peer,
    BoardActor Ci,
    BoardActor NoGrant,
    BoardActor Outsider);

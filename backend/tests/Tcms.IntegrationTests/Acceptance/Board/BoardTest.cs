using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Acceptance.Board;

/// <summary>The base of the plan 037 acceptance tests: a <see cref="BoardWorld"/> and its <see cref="BoardStage"/> of their own for every test.</summary>
public abstract class BoardTest : ApiTest
{
    private BoardWorld? world;
    private BoardStage? stage;
    private BoardSeeder? seeder;

    protected BoardWorld World => world ?? throw new InvalidOperationException("The world is not seeded; SeedTheWorld has not run.");

    protected BoardStage Stage => stage ?? throw new InvalidOperationException("The world is not seeded; SeedTheWorld has not run.");

    /// <summary>An issue's marks, the role holders, releases and audit rows, as <c>tcms_owner</c> with the company set.</summary>
    protected static BoardProbe BoardRows => new(Suite.OwnerConnectionString);

    protected static StackProbe StackRows => new(Suite.OwnerConnectionString);

    protected IssueClient MemberIssues => Api.Issues(World.Member.Token);

    protected BoardClient MemberBoards => Api.Boards(World.Member.Token);

    protected BoardClient ManagerBoards => Api.Boards(World.Manager.Token);

    protected WorkflowClient ManagerWorkflows => Api.Workflows(World.Manager.Token);

    /// <summary>The seeded actor called <c>Manager</c>, <c>Member</c>, <c>Peer</c>, <c>Ci</c>, <c>NoGrant</c> or <c>Outsider</c>.</summary>
    protected BoardActor Actor(string name) => name switch
    {
        "Manager" => World.Manager,
        "Member" => World.Member,
        "Peer" => World.Peer,
        "Ci" => World.Ci,
        "NoGrant" => World.NoGrant,
        "Outsider" => World.Outsider,
        _ => throw new ArgumentOutOfRangeException(nameof(name), name, "No such actor in the world."),
    };

    protected Task<BoardActor> MemberAssistantAsync() => Seeder.AssistantOfAsync(World.Member, "milo-bot");

    protected Task<BoardActor> NoGrantAssistantAsync() => Seeder.AssistantOfAsync(World.NoGrant, "zed-bot");

    /// <summary>The cards of the board's lanes, whatever the swimlane.</summary>
    protected static IReadOnlyList<Tcms.Http.Contract.BoardIssueCard> CardsOf(Tcms.Http.Contract.BoardContents contents)
    {
        ArgumentNullException.ThrowIfNull(contents);
        return contents.Lanes.SelectMany(lane => lane.Cards).ToList();
    }

    private BoardSeeder Seeder => seeder ?? throw new InvalidOperationException("The world is not seeded; SeedTheWorld has not run.");

    [SetUp]
    public async Task SeedTheWorld()
    {
        seeder = new BoardSeeder(
            Seed, BoardRows, TrackerRows, StackRows, Api, IssuedSessionAsync, TargetNow, Cancellation);
        (world, stage) = await seeder.SeedAsync();
    }
}

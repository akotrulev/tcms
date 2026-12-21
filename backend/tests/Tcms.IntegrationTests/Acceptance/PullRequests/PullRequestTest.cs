using Tcms.IntegrationTests.Acceptance.Board;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.PullRequests;

/// <summary>
/// The base of the plan 038 acceptance tests: the plan 037 <see cref="BoardTest"/> world (Acme's Yard with Mara the Manager, Milo and Nora Members, Zed with no
/// grant, a CI credential, and Umbra with its Manager) and a <see cref="PullRequestFlow"/> over it.
/// </summary>
public abstract class PullRequestTest : BoardTest
{
    private PullRequestFlow? flow;
    private StateGridFlow? grid;
    private CompleteGridFlow? complete;
    private ParseProjectStage? parse;
    private ScenarioFlow? scenes;

    protected static PullRequestProbe Pulls => new(Suite.OwnerConnectionString);

    protected PullRequestFlow Flow => flow ?? throw new InvalidOperationException("The flow is not open; OpenTheFlow has not run.");

    protected StateGridFlow Grid => grid ?? throw new InvalidOperationException("The flow is not open; OpenTheFlow has not run.");

    protected ScenarioFlow Scenes => scenes ?? throw new InvalidOperationException("The flow is not open; OpenTheFlow has not run.");

    protected ParseProjectStage Parse => parse ?? throw new InvalidOperationException("The flow is not open; OpenTheFlow has not run.");

    protected CompleteGridFlow Complete => complete ?? throw new InvalidOperationException("The flow is not open; OpenTheFlow has not run.");

    /// <summary>An Umbra project keyed like Acme's Yard (<c>YRD</c>), its own Manager and members, and its first issue <c>YRD-1</c> in Backend.</summary>
    protected async Task<UmbraTwin> UmbraTwinAsync()
    {
        var uma = await Seed.TrackerMemberAsync(World.UmbraCompany, "Uma Manager", Cancellation);
        var ulf = await Seed.TrackerMemberAsync(World.UmbraCompany, "Ulf Member", Cancellation);
        var ursa = await Seed.TrackerMemberAsync(World.UmbraCompany, "Ursa Peer", Cancellation);
        var token = await IssuedSessionAsync(uma, World.UmbraCompany);
        var stage = new BoardStage(
            Api, Seed, BoardRows, TrackerRows, StackRows, World.UmbraCompany, new BoardPeople(uma, token, ulf, ursa), TargetNow, Cancellation);
        var project = await stage.ProjectAsync("YRD", ProjectShape.Yard);
        var key = await stage.CardAsync(project, Tcms.Http.Contract.IssueStatusRole.TO_DO, "Twin", project.Backend, Placement.Tagged);
        return new UmbraTwin(project, token, key);
    }

    /// <summary>The bearer of <paramref name="who"/>: a world actor, <c>Anonymous</c>, <c>MemberAssistant</c> or <c>ManagerAssistant</c>.</summary>
    protected async Task<string> TokenOfAsync(string who) => who switch
    {
        "Anonymous" => string.Empty,
        "MemberAssistant" => (await MemberAssistantAsync()).Token,
        "ManagerAssistant" => (await Flow.AssistantOfAsync(World.Manager, "mara-bot")).Token,
        _ => Actor(who).Token,
    };

    [SetUp]
    public void OpenTheFlow()
    {
        flow = new PullRequestFlow(Api, World, Stage, Pulls, BoardRows, Seed, TargetNow, Cancellation);
        grid = new StateGridFlow(flow);
        parse = new ParseProjectStage(flow, Stage);
        scenes = new ScenarioFlow(flow, Stage, Api, World, StackRows, Cancellation);
        complete = new CompleteGridFlow(flow, Stage, StackRows, Pulls, Seed, World, Cancellation);
    }
}

/// <summary>Umbra's project with Acme's Yard key: its Manager's session and its one issue.</summary>
public sealed record UmbraTwin(BoardProject Project, string ManagerToken, string IssueKey);

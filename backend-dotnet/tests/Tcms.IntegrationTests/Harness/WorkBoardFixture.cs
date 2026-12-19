using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The base of <c>work.BoardEndpointTests</c>' nested fixtures (plan 030 Q3): each test seeds a world of its own and reads the
/// board as one of its people. Nested fixtures inherit the category.
/// </summary>
[Category("BothBackends")]
public abstract class WorkBoardFixture : BothBackendsTest
{
    private WorkBoardWorld? world;

    protected WorkBoardWorld World => world ?? throw new InvalidOperationException("The world is not seeded.");

    protected string Lead { get; private set; } = string.Empty;

    protected string Viewer { get; private set; } = string.Empty;

    protected string NoGrant { get; private set; } = string.Empty;

    protected string Teammate { get; private set; } = string.Empty;

    protected string Outsider { get; private set; } = string.Empty;

    [SetUp]
    public async Task SeedTheBoard()
    {
        world = await new WorkBoardSeeder(Seed, Cancellation).SeedAsync();
        Lead = await IssuedSessionAsync(World.Lead, World.CompanyId);
        Viewer = await IssuedSessionAsync(World.Viewer, World.CompanyId);
        NoGrant = await IssuedSessionAsync(World.NoGrant, World.CompanyId);
        Teammate = await IssuedSessionAsync(World.Teammate, World.CompanyId);
        Outsider = await IssuedSessionAsync(World.Outsider, World.CompanyId);
    }

    /// <summary>A project's board, asked as the SPA asks it: <c>mine</c> always sent.</summary>
    protected Task<IReadOnlyList<BoardCard>> ProjectBoardAsync(string session, Guid projectId, bool mine = false) =>
        Api.Boards(session).ReadAsync(new BoardQuery { ProjectId = projectId, Mine = mine }, Cancellation);

    /// <summary>The caller's own board across every project.</summary>
    protected Task<IReadOnlyList<BoardCard>> MyWorkAsync(string session) =>
        Api.Boards(session).ReadAsync(new BoardQuery { Mine = true }, Cancellation);

    protected Task<IReadOnlyList<BoardCard>> TeamBoardAsync(string session, Guid teamId, Guid? projectId = null) =>
        Api.Boards(session).ReadAsync(new BoardQuery { TeamId = teamId, ProjectId = projectId }, Cancellation);
}

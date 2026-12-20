using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Board;

/// <summary>Writes a <see cref="BoardWorld"/> and the <see cref="BoardStage"/> that arranges over it, fresh for every test.</summary>
public sealed class BoardSeeder(
    Seed seed,
    BoardProbe board,
    TrackerProbe tracker,
    StackProbe stacks,
    ApiClient api,
    Func<Guid, Guid, Task<string>> signIn,
    DateTimeOffset now,
    CancellationToken cancellationToken)
{
    public async Task<(BoardWorld World, BoardStage Stage)> SeedAsync()
    {
        var company = await seed.TrackerCompanyAsync(cancellationToken);
        var umbra = await seed.TrackerCompanyAsync(cancellationToken);
        var umbraProject = await seed.TrackerProjectAsync(umbra, "UMB", "Umbra project", cancellationToken);
        var manager = await seed.TrackerMemberAsync(company, "Mara Manager", cancellationToken);
        var member = await seed.TrackerMemberAsync(company, "Milo Member", cancellationToken);
        var peer = await seed.TrackerMemberAsync(company, "Nora Peer", cancellationToken);
        var noGrant = await seed.TrackerMemberAsync(company, "Zed Nowhere", cancellationToken);
        var outsider = await seed.TrackerMemberAsync(umbra, "Otto Outsider", RoleIds.Manager, [umbraProject], cancellationToken);

        var managerSession = await signIn(manager, company);
        var memberSession = await signIn(member, company);
        var peerSession = await signIn(peer, company);
        var outsiderSession = await signIn(outsider, umbra);
        var stage = new BoardStage(
            api, seed, board, tracker, stacks, company, new BoardPeople(manager, managerSession, member, peer), now, cancellationToken);
        var yard = await stage.ProjectAsync("YRD", ProjectShape.Yard);

        var ciSecret = SecretMint.ApiToken();
        await seed.ProjectApiTokenAsync(
            company, manager, RoleIds.AutomationService, yard.Id, "board-ci", ciSecret, cancellationToken);
        await seed.StoryRowAsync(umbra, umbraProject, "UMB-1", "Umbra story", cancellationToken);
        var umbraBoards = await api.Boards(outsiderSession).ListAsync(umbraProject, cancellationToken);

        var world = new BoardWorld(
            company,
            umbra,
            umbraProject,
            "UMB-1",
            umbraBoards[0].Id,
            await stacks.StackIdAsync(umbra, umbraProject, "Main", cancellationToken),
            yard,
            new BoardActor(manager, managerSession),
            new BoardActor(member, memberSession),
            new BoardActor(peer, peerSession),
            new BoardActor(manager, ciSecret.Secret),
            new BoardActor(noGrant, await signIn(noGrant, company)),
            new BoardActor(outsider, outsiderSession));
        return (world, stage);
    }

    /// <summary>An assistant of <paramref name="owner"/>, connected as the owner's own session, reaching what the owner reaches.</summary>
    public async Task<BoardActor> AssistantOfAsync(BoardActor owner, string name)
    {
        ArgumentNullException.ThrowIfNull(owner);
        var issued = await api.Assistants(owner.Token).ConnectAsync(new AssistantInput(name, null), HttpStatusCode.Created, cancellationToken);
        return new BoardActor(owner.Id, issued.Secret);
    }
}

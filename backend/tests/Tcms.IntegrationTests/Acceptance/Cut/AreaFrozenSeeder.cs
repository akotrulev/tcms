using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Board;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Cut;

/// <summary>A bug and a story with one task under it, all done and in Backend's release.</summary>
public sealed record AreaFrozenCards(string Bug, string Story, string Task);

/// <summary>Puts <see cref="AreaFrozenCards"/> into the open release of the Yard's Backend stack, ready to be cut.</summary>
public sealed class AreaFrozenSeeder(BoardStage stage, Seed seed, Guid company, DateTimeOffset now, CancellationToken cancellationToken)
{
    public async Task<AreaFrozenCards> SeedAsync(BoardProject yard)
    {
        ArgumentNullException.ThrowIfNull(yard);
        var bug = await stage.CardAsync(
            yard, IssueStatusRole.DONE, "Card declined twice", yard.Backend, Placement.Included, typeName: "Bug");
        var story = await stage.CardAsync(
            yard, IssueStatusRole.DONE, "Pay with a saved card", yard.Backend, Placement.Included, typeName: "Story");
        var task = await stage.CreateAsync(yard, "Sub-task", "Store the card", ("parentKey", story));
        await stage.PutInStatusAsync(task, await stage.StatusAsync(yard, IssueStatusRole.DONE));
        await seed.PlaceIssueRowAsync(company, task, yard.Backend.Id, yard.Backend.OpenRelease, now, cancellationToken);
        return new AreaFrozenCards(bug, story, task);
    }
}

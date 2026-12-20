using Tcms.Http.Contract;
using Tcms.Tracker;
using Tcms.Tracker.Boards;

namespace Tcms.IntegrationTests.Harness;

/// <summary>A run of placements against one neighbour: the order the backlog must be in after it.</summary>
public sealed record SqueezeRun(IReadOnlyList<string> ExpectedOrder);

/// <summary>
/// The first respace of a run of placements: what the placement answered, and the order the backlog held before it with the placed
/// issue moved to where it was sent.
/// </summary>
public sealed record Respace(RankResult Result, IReadOnlyList<string> ExpectedOrder);

/// <summary>Issues placed in one project's backlog through <c>IRankService</c>, as one person (plan 030 Q2).</summary>
public sealed class RankFlow(
    TrackerServices services, TrackerProbe rows, IssueRows issues, Guid companyId, Guid projectId, Guid userId, CancellationToken cancellationToken)
{
    public Task<TrackerGate<RankOutcome>> PlaceAsync(string key, string? afterKey, string? beforeKey) =>
        services.CallAsync<IRankService, TrackerGate<RankOutcome>>(
            ranks => ranks.PlaceAsync(userId, key, new RankInput(afterKey, beforeKey), cancellationToken), cancellationToken);

    public async Task<RankResult> PlacedAsync(string key, string? afterKey, string? beforeKey) =>
        TrackerAnswers.Arm<RankOutcome.Placed, RankOutcome>(await PlaceAsync(key, afterKey, beforeKey)).Result;

    public async Task<IReadOnlyDictionary<string, IReadOnlyList<string>>> RefusedAsync(string key, string? afterKey, string? beforeKey) =>
        TrackerAnswers.Arm<RankOutcome.Invalid, RankOutcome>(await PlaceAsync(key, afterKey, beforeKey)).Errors;

    /// <summary>
    /// <paramref name="times"/> new issues, each placed before the one placed last, starting at <paramref name="bottom"/> of the pair
    /// <paramref name="top"/>, <paramref name="bottom"/>.
    /// </summary>
    public async Task<SqueezeRun> SqueezeAsync(string top, string bottom, int times)
    {
        var expected = new List<string> { top, bottom };
        var pivot = bottom;
        foreach (var squeeze in Enumerable.Range(0, times))
        {
            var moved = await issues.TaskAsync($"squeeze {squeeze}");
            await PlacedAsync(moved, null, pivot);
            expected.Insert(expected.IndexOf(pivot), moved);
            pivot = moved;
        }

        return new SqueezeRun(expected);
    }

    /// <summary>Squeezes until a placement says it respaced the project; none within <paramref name="atMost"/> is the finding.</summary>
    public async Task<Respace> SqueezeUntilRespacedAsync(string bottom, int atMost)
    {
        var pivot = bottom;
        foreach (var squeeze in Enumerable.Range(0, atMost))
        {
            var moved = await issues.TaskAsync($"squeeze {squeeze}");
            var expected = (await rows.RankedKeysAsync(companyId, projectId, cancellationToken)).ToList();
            var result = await PlacedAsync(moved, null, pivot);
            if (result.Rebalanced)
            {
                expected.Remove(moved);
                expected.Insert(expected.IndexOf(pivot), moved);
                return new Respace(result, expected);
            }

            pivot = moved;
        }

        throw new AssertionException($"No respace in {atMost} placements: the growth bound never fired.");
    }
}

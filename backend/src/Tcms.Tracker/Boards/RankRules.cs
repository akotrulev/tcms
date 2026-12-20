using Tcms.Http.Contract;

namespace Tcms.Tracker.Boards;

/// <summary>
/// The rules and the arithmetic of the fractional rank — the Java <c>RankService</c>'s. A placement is relative to a neighbour
/// and never a number: two people dragging at once would each send a midpoint of a list read seconds ago.
/// </summary>
internal static class RankRules
{
    /// <summary>Past this many fractional digits the project is respaced; exact halving reaches it after a dozen squeezes.</summary>
    public const int MaxScale = 12;

    private const decimal Spacing = 1024m;

    /// <summary>The neighbour the request names, or why it names none. Exactly one of the two keys, and not the issue itself.</summary>
    public static (RankNeighbour? Neighbour, RankOutcome.Invalid? Refusal) Read(string movedKey, RankInput input)
    {
        var after = string.IsNullOrWhiteSpace(input.AfterKey) ? null : input.AfterKey;
        var before = string.IsNullOrWhiteSpace(input.BeforeKey) ? null : input.BeforeKey;
        if (after is not null && before is not null)
        {
            return (null, Refusal(
                "afterKey",
                "Send the issue above OR the issue below, not both. The server computes the rank between them from what it reads "
                + "now, which is what keeps two people dragging at once from overwriting each other."));
        }

        if (after is null && before is null)
        {
            return (null, Refusal(
                "afterKey",
                "Name the issue this one should sit after, or the issue it should sit before. A rank is a position between two "
                + "rows, never a number."));
        }

        var neighbour = after is not null ? new RankNeighbour(after, true) : new RankNeighbour(before!, false);
        return neighbour.Key == movedKey
            ? (null, Refusal(neighbour.Field, "An issue cannot be placed relative to itself."))
            : (neighbour, null);
    }

    public static RankOutcome.Invalid Unknown(RankNeighbour neighbour) =>
        Refusal(neighbour.Field, $"There is no issue called {neighbour.Key}.");

    /// <summary>A rank is project-wide: a midpoint against another project's number describes no order.</summary>
    public static RankOutcome.Invalid OtherProject(RankNeighbour neighbour) =>
        Refusal(
            neighbour.Field,
            $"{neighbour.Key} is in another project. An issue is ranked among its own project's work, so a neighbour from a "
            + "different one describes no gap.");

    /// <summary>
    /// Halving is exact in base ten, so the answer is neither neighbour; an open end steps a whole spacing instead of halving
    /// towards nothing. The midpoint's trailing zeros are dropped, so its scale says how much precision it takes.
    /// </summary>
    public static decimal Midpoint(decimal? lower, decimal? upper) => (lower, upper) switch
    {
        (null, null) => Spacing,
        (null, { } above) => above - Spacing,
        ({ } below, null) => below + Spacing,
        ({ } below, { } above) => (below + above) / 2 / 1.0000000000000000000000000000m,
    };

    private static RankOutcome.Invalid Refusal(string field, string message) => new(FieldErrors.One(field, message));
}

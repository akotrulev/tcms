using Tcms.Http.Contract;

namespace Tcms.Tracker.Boards;

/// <summary>
/// Why a submitted board cannot be stored — the Java <c>BoardConfigService#validate</c> and <c>#validateClaims</c>. A status
/// claimed by nothing is not refused: a board claims a subset, and <see cref="BoardCoverageService"/> reports the gap.
/// </summary>
internal static class BoardRules
{
    /// <summary>The first rule the board breaks, or null. <paramref name="known"/> is the project's statuses by id.</summary>
    public static BoardConfigOutcome.Unprocessable? Refusal(BoardInput input, IReadOnlyDictionary<Guid, string> known) =>
        Shape(input) ?? Claims(input.Columns, known);

    private static BoardConfigOutcome.Unprocessable? Shape(BoardInput input)
    {
        if (string.IsNullOrWhiteSpace(input.Name))
        {
            return new("A board needs a name", "The board picker lists boards by name.");
        }

        if (input.Columns is null || input.Columns.Count == 0)
        {
            return new(
                "A board needs at least one column",
                "A board with no columns claims none of the project's statuses, and every status has to be claimed by exactly one.");
        }

        foreach (var column in input.Columns)
        {
            if (string.IsNullOrWhiteSpace(column?.Name))
            {
                return new("Every column needs a name", "A column with no name is a column nobody can be asked to drop onto.");
            }

            if (column.StatusIds is null || column.StatusIds.Count == 0)
            {
                return new(
                    "Every column claims at least one status",
                    $"Column '{column.Name.Trim()}' claims none, so no card could ever be in it.");
            }
        }

        return null;
    }

    private static BoardConfigOutcome.Unprocessable? Claims(
        IReadOnlyList<BoardColumnInput> columns, IReadOnlyDictionary<Guid, string> known)
    {
        var claimed = columns.SelectMany(column => column.StatusIds).ToList();
        var foreign = claimed.Distinct().Count(statusId => !known.ContainsKey(statusId));
        if (foreign > 0)
        {
            return new(
                "That is not a status of this project",
                $"{foreign} of the claimed statuses belong to another project's workflow, or have been removed from this one.");
        }

        var twice = claimed.GroupBy(statusId => statusId).Where(group => group.Count() > 1).Select(group => known[group.Key]).ToList();
        if (twice.Count > 0)
        {
            return new(
                "One status, one column",
                $"Claimed by more than one column: {string.Join(", ", twice.Order(StringComparer.Ordinal))}. Every drop into "
                + "either column would mean the same status, so the board would move an issue and leave the card where it was.");
        }

        return columns.FirstOrDefault(column => !column.StatusIds.Contains(column.DefaultStatusId)) is { } wrong
            ? new(
                "A column defaults to a status it claims",
                $"Column '{wrong.Name.Trim()}' defaults to a status it does not claim, so a card dropped into it would move to a "
                + "status the column does not show and disappear from the board.")
            : null;
    }
}

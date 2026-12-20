using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness;

/// <summary>What the work-board tests read off a list of cards (plan 030 Q3); a card that is not there fails the test by name.</summary>
public static class BoardCards
{
    public static IReadOnlyList<string?> KeysOfKind(this IReadOnlyList<BoardCard> board, BoardCardKind kind) =>
        board.Where(card => card.Kind == kind).Select(card => card.LinkedKey).ToList();

    public static IReadOnlyList<string> Titles(this IReadOnlyList<BoardCard> board) => board.Select(card => card.Title).ToList();

    public static IReadOnlyList<string> ProjectKeys(this IReadOnlyList<BoardCard> board) => board.Select(card => card.ProjectKey).ToList();

    /// <summary>Who each card is assigned to; an unassigned card reads as null.</summary>
    public static IReadOnlyList<Guid?> AssigneeIds(this IReadOnlyList<BoardCard> board) => board.Select(card => card.Assignee?.Id).ToList();

    /// <summary>The first card of <paramref name="kind"/> about <paramref name="linkedKey"/>.</summary>
    public static BoardCard CardOfKind(this IReadOnlyList<BoardCard> board, BoardCardKind kind, string linkedKey) =>
        board.FirstOrDefault(card => card.Kind == kind && card.LinkedKey == linkedKey)
        ?? throw new AssertionException($"No {kind} card for {linkedKey} on the board: {Listed(board)}");

    /// <summary>The card whose id is <paramref name="id"/>: for an issue, its key.</summary>
    public static BoardCard CardFor(this IReadOnlyList<BoardCard> board, string id) =>
        board.FirstOrDefault(card => card.Id == id) ?? throw new AssertionException($"No card {id} on the board: {Listed(board)}");

    private static string Listed(IReadOnlyList<BoardCard> board) =>
        string.Join(", ", board.Select(card => $"{card.Kind} {card.LinkedKey} {card.Id}"));
}

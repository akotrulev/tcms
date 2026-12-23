using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Acceptance.Refinement;

/// <summary>One line per item, so that an assertion states a whole list as literals.</summary>
public static class FilingLines
{
    /// <summary><c>title: added</c>, or <c>title: REASON</c>.</summary>
    public static string[] Outcomes(RefinementOutcome outcome)
    {
        ArgumentNullException.ThrowIfNull(outcome);
        return outcome.Items.Select(item => $"{item.Title}: {(item.Added ? "added" : item.Skipped.ToString())}").ToArray();
    }

    /// <summary><c>kind | type | stack | title</c>, a dash where the item has none.</summary>
    public static string[] Items(IEnumerable<RefinementItem> items) =>
        items.Select(item => $"{item.Kind} | {item.Type?.Name ?? "-"} | {item.Stack?.Name ?? "-"} | {item.Title}").ToArray();

    /// <summary><c>title: stack</c> of the proposed issues, <c>no stack</c> where there is none.</summary>
    public static string[] Stacks(IEnumerable<RefinementItem> items) =>
        items.Select(item => $"{item.Title}: {item.Stack?.Name ?? "no stack"}").ToArray();

    public static string[] Titles(IEnumerable<RefinementItem> items) => items.Select(item => item.Title).ToArray();
}

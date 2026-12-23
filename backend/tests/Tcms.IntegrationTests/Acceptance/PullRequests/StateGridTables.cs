using Tcms.IntegrationTests.Acceptance.Board;

namespace Tcms.IntegrationTests.Acceptance.PullRequests;

/// <summary>
/// The literal cells of TD2's W-S1…W-S7, row for row as the document prints them (<c>docs/test-cases/038-cards-follow-pull-requests.md</c>, "W-S1 …"). The six codes of a
/// line are the second-link columns N, O, OF, D, M, H; nothing here derives a cell from a rule.
/// </summary>
public static class StateGridTables
{
    public static IEnumerable<TestCaseData> WS1 => GridRows.Of(
        "WS1",
        ["AC4", "AC5", "AC11"],
        ["TP-088", "TP-036", "TP-044", "TP-121"],
        "TC-PRS-027",
        ["New", "To do", "Working", "In review", "Done"],
        [
            ["→IR", "→IR", "→IR", "→IR", "→IR", "→IR"],
            ["→IR", "→IR", "→IR", "→IR", "→IR", "→IR"],
            ["→IR", "→IR", "→IR", "→IR", "→IR", "→IR"],
            ["=", "=", "=", "=", "=", "="],
            ["=", "=", "=", "=", "=", "="],
        ],
        GridChange.Opened, GridChange.Reopened, GridChange.ReadyForReview);

    public static IEnumerable<TestCaseData> WS2 => GridRows.Of(
        "WS2",
        ["AC5", "AC11"],
        ["TP-088", "TP-045"],
        "TC-PRS-028",
        ["New", "Refining", "To do", "Working", "In review", "Done"],
        [
            ["→W", "→W", "→W", "→W", "→W", "→W"],
            ["→W", "→W", "→W", "→W", "→W", "→W"],
            ["→W", "→W", "→W", "→W", "→W", "→W"],
            ["=", "=", "=", "=", "=", "="],
            ["=", "=", "=", "=", "=", "="],
            ["=", "=", "=", "=", "=", "="],
        ],
        GridChange.OpenedDraft, GridChange.ReopenedDraft);

    public static IEnumerable<TestCaseData> WS3 => GridRows.Of(
        "WS3",
        ["AC5", "AC11", "Q-6"],
        ["TP-088", "TP-046", "TP-047"],
        "TC-PRS-029",
        ["New", "To do", "Working", "In review", "Done"],
        [
            ["=", "=", "=", "=", "=", "="],
            ["=", "=", "=", "=", "=", "="],
            ["=", "=", "=", "=", "=", "="],
            ["→W", "=", "→W", "→W", "→W", "→W"],
            ["=", "=", "=", "=", "=", "="],
        ],
        GridChange.ToDraft);

    public static IEnumerable<TestCaseData> WS4 => GridRows.Of(
        "WS4",
        ["AC10", "AC9", "AC11"],
        ["TP-088", "TP-050", "TP-072", "TP-073", "TP-074"],
        "TC-PRS-030",
        ["New", "To do", "Working", "In review", "Done"],
        [
            ["=", "=", "=", "=", "=", "→D"],
            ["=", "=", "=", "=", "=", "→D"],
            ["=", "=", "=", "=", "=", "→D"],
            ["→W", "=", "→W", "→W", "→W", "→D"],
            ["=", "=", "=", "=", "=", "=h"],
        ],
        GridChange.Closed);

    public static IEnumerable<TestCaseData> WS5 => GridRows.Of(
        "WS5",
        ["AC10", "AC11"],
        ["TP-088", "TP-075"],
        "TC-PRS-031",
        ["New", "To do", "Working", "In review", "Done"],
        [
            ["=", "=", "=", "=", "=", "→D"],
            ["=", "=", "=", "=", "=", "→D"],
            ["=", "=", "=", "=", "=", "→D"],
            ["→W", "=", "→W", "→W", "→W", "→D"],
            ["=", "=", "=", "=", "=", "=h"],
        ],
        GridChange.EditedKeyOut);

    public static IEnumerable<TestCaseData> WS6 => GridRows.Of(
        "WS6",
        ["AC6", "AC9", "AC11", "Q-11"],
        ["TP-088", "TP-052", "TP-068", "TP-091"],
        "TC-PRS-032",
        ["New", "To do", "Working", "In review", "Done"],
        [
            ["→D", "held", "→D", "held", "→D", "→D"],
            ["→D", "held", "→D", "held", "→D", "→D"],
            ["→D", "held", "→D", "held", "→D", "→D"],
            ["→D", "held", "→D", "held", "→D", "→D"],
            ["=", "held", "=", "held", "=", "=h"],
        ],
        GridChange.MergedDefault);

    public static IEnumerable<TestCaseData> WS7 => GridRows.Of(
        "WS7",
        ["AC12", "AC9", "AC11"],
        ["TP-088", "TP-054", "TP-070"],
        "TC-PRS-033",
        ["New", "To do", "Working", "In review", "Done"],
        [
            ["=", "=", "=", "=", "=", "→D"],
            ["=", "=", "=", "=", "=", "→D"],
            ["=", "=", "=", "=", "=", "→D"],
            ["=", "=", "=", "=", "=", "→D"],
            ["=", "=", "=", "=", "=", "=h"],
        ],
        GridChange.MergedElsewhere);

    /// <summary>W-S8: the pull request under change is from a fork. Each row is a change, a status before, the second link, the cell's code and whether the link is still listed.</summary>
    public static IEnumerable<TestCaseData> WS8()
    {
        var criteria = new[] { "AC19", "AC9" };
        var plans = new[] { "TP-089", "TP-090", "TP-091", "TP-023", "TP-088", "TP-118" };
        GridChange[] quiet = [GridChange.Opened, GridChange.Reopened, GridChange.ReadyForReview, GridChange.OpenedDraft, GridChange.ToDraft, GridChange.Closed, GridChange.EditedKeyOut];
        foreach (var change in quiet)
        {
            foreach (var status in new[] { "New", "To do", "Working", "In review", "Done" })
            {
                yield return Fork(criteria, plans, change, status, "N", "=");
            }

            yield return Fork(criteria, plans, change, "In review", "O", "=");
        }

        yield return Fork(criteria, plans, GridChange.MergedDefault, "New", "N", "→D");
        yield return Fork(criteria, plans, GridChange.MergedDefault, "To do", "N", "→D");
        yield return Fork(criteria, plans, GridChange.MergedDefault, "Working", "N", "→D");
        yield return Fork(criteria, plans, GridChange.MergedDefault, "In review", "N", "→D");
        yield return Fork(criteria, plans, GridChange.MergedDefault, "Done", "N", "=");
        yield return Fork(criteria, plans, GridChange.MergedDefault, "In review", "O", "held");
        yield return Fork(criteria, plans, GridChange.MergedDefault, "In review", "D", "held");
        yield return Fork(criteria, plans, GridChange.MergedDefault, "In review", "OF", "→D");
        yield return Fork(criteria, plans, GridChange.MergedElsewhere, "In review", "N", "=");
        // An open fork holds nothing back, so the other merge completed at once and this one finds none held.
        yield return Fork(criteria, plans, GridChange.MergedElsewhere, "In review", "H", "=h");
    }

    private static TestCaseData Fork(string[] criteria, string[] plans, GridChange change, string status, string column, string code)
    {
        var flags = change == GridChange.EditedKeyOut ? Array.Empty<bool>() : new[] { true };
        var data = new TestCaseData(status, column, code, change, flags).SetName($"WS8 fork {change} · {status} × {column} → {code}");
        foreach (var category in criteria.Concat(plans).Append("TC-PRS-034"))
        {
            data.SetCategory(category);
        }

        return data;
    }
}

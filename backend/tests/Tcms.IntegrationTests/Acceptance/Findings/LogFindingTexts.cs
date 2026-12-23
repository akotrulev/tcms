namespace Tcms.IntegrationTests.Acceptance.Findings;

/// <summary>
/// TD2's worked texts <c>W-T1</c>, <c>W-T2</c>, <c>W-EX</c>, <c>W-R1</c> and <c>W-R2</c> in full. Only the issue keys and attachment ids
/// the case calls stand-ins are substituted.
/// </summary>
public static class LogFindingTexts
{
    public const string SeenAgain = "Seen again by testing in Backend 2.4.0 (finding 1).";

    public static string FirstBug(string storyKey, Guid screenshot, Guid log) =>
        Normalized(
            $"""
            ## Steps to reproduce
            1. Sign in as tester.anna and open payment PAY-881.
            2. Refund 512.00 EUR.
            3. Press Confirm.

            ## Expected result
            A refund above 500.00 EUR asks for a second approver before it is sent.

            Source: {storyKey} acceptance criterion 1

            ## Actual result
            The refund is sent at once; no second approver is asked.

            ## Environment
            stage · build 2.4.0+318 · account: tester.anna, payment PAY-881

            ## Evidence
            ![refund-total.png](attachment:{screenshot:D})
            [api.log](attachment:{log:D})

            Found while testing {storyKey} in Backend 2.4.0 (finding 1).
            """);

    public static string ThirdBug() =>
        Normalized(
            """
            ## Steps to reproduce
            1. Sign in as tester.anna.
            2. Open the refunds page and scroll to the foot.

            ## Expected result
            The footer shows the year 2026.

            Source: Brand rules, section Footer

            ## Actual result
            The footer shows the year 2025.

            ## Environment
            stage · build 2.4.0+318 · account: tester.anna

            ## Evidence
            No file: Seen on screen; the run keeps no screenshot.

            Found while testing Backend 2.4.0 (finding 3).
            """);

    /// <summary>A text with one kind of line break and nothing trailing.</summary>
    public static string Normalized(string? text) => (text ?? string.Empty).ReplaceLineEndings("\n").TrimEnd();

    /// <summary>The lines of a comment that say something, in order.</summary>
    public static IReadOnlyList<string> Lines(string text) =>
        Normalized(text).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    /// <summary>The first line of a comment.</summary>
    public static string FirstLine(string text) => Lines(text)[0];

    /// <summary>Everything under the first line, without the blank lines between.</summary>
    public static string UnderFirstLine(string text)
    {
        var normalized = Normalized(text);
        var end = normalized.IndexOf('\n', StringComparison.Ordinal);
        return end < 0 ? string.Empty : normalized[(end + 1)..].TrimStart('\n');
    }
}

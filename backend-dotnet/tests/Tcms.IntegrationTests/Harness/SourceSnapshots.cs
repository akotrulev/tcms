using Tcms.Tracker.Imports;

namespace Tcms.IntegrationTests.Harness;

/// <summary>The Java <c>ImportTestBase.snapshot</c>: one issue of each shape the preview has to say something about.</summary>
public static class SourceSnapshots
{
    private static readonly DateTimeOffset IssuedAt = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset CommentedAt = new(2026, 1, 2, 0, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// <paramref name="issueCount"/> issues keyed <c>&lt;prefix&gt;-n</c>. <c>New</c> is one of the statuses the project
    /// defaults seed and <c>Awaiting Triage</c> is not, so one mapping row comes back matched and the other unmatched.
    /// </summary>
    public static SourceProjectSnapshot Of(string keyPrefix, int issueCount) =>
        new(
            [.. Enumerable.Range(1, issueCount).Select(index => Issue(keyPrefix, index))],
            [new SourceStatus("New", "new", (issueCount + 1) / 2), new SourceStatus("Awaiting Triage", "indeterminate", issueCount / 2)],
            [new SourceType("Story", false, (issueCount + 1) / 2), new SourceType("Bug", false, issueCount / 2)],
            [new SourceVersion("1.4.0", false)],
            [new SourcePerson("Someone Else", "someone@northwind.test")],
            [new SourceField("Story Points", "number", false, issueCount), new SourceField("Squad", "option", true, issueCount)],
            42);

    private static SourceIssue Issue(string keyPrefix, int index) =>
        new(
            $"{keyPrefix}-{index}",
            index % 2 == 0 ? "Bug" : "Story",
            index % 2 == 0 ? "Awaiting Triage" : "New",
            $"Issue {index}",
            "As read from the source.",
            null,
            null,
            null,
            null,
            ["imported"],
            ["1.4.0"],
            ["Sprint 12"],
            index,
            IssuedAt,
            [new SourceComment("Someone Else", "someone@northwind.test", "A comment the import keeps.", CommentedAt)]);
}

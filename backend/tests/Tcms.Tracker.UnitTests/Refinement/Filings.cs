using Tcms.Tracker.Refinement;

namespace Tcms.Tracker.UnitTests.Refinement;

/// <summary>Filings and the facts they are judged against: two active stacks and one child type of each kind.</summary>
internal static class Filings
{
    public static readonly Guid Backend = new("00000000-0000-0000-0000-0000000000b1");

    public static readonly Guid Frontend = new("00000000-0000-0000-0000-0000000000f1");

    public static readonly ChildType SubTask = new(new Guid("00000000-0000-0000-0000-000000000001"), "Sub-task", true);

    public static readonly ChildType Story = new(new Guid("00000000-0000-0000-0000-000000000002"), "Story", false);

    public static FilingFacts Facts(
        IReadOnlyList<ActiveStack>? stacks = null,
        IReadOnlyList<string>? criteria = null,
        IReadOnlyList<LiveChild>? children = null,
        IReadOnlyList<RejectedText>? rejected = null) =>
        new(
            [SubTask, Story],
            stacks ?? [new ActiveStack(Backend, "Backend"), new ActiveStack(Frontend, "Frontend")],
            criteria ?? [],
            children ?? [],
            rejected ?? []);

    public static FilingContent Of(
        IReadOnlyList<string>? criteria = null,
        IReadOnlyList<FiledIssue>? issues = null,
        IReadOnlyList<string>? questions = null) =>
        new(null, questions ?? [], criteria ?? [], issues ?? []);

    public static FiledIssue Issue(
        string title,
        string? stack = "Backend",
        string type = "Sub-task",
        string? reference = null,
        params string[] needs) =>
        new(reference, type, title, null, stack, [], needs);

    public static string[] Numbered(string prefix, int count) =>
        Enumerable.Range(1, count).Select(number => $"{prefix} {number}").ToArray();
}

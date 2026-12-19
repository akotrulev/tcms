using Tcms.Http.Contract;
using Tcms.Tracker.Issues;

namespace Tcms.Tracker.UnitTests.Issues;

/// <summary>The work table's five sorts and its default, each over three rows that order differently under every key.</summary>
[TestFixture]
public sealed class IssueSortTests
{
    private static readonly Guid First = new("2f000000-0000-4000-8000-0000000000f1");
    private static readonly Guid Second = new("2f000000-0000-4000-8000-0000000000f2");

    private static readonly IReadOnlyList<Tcms.Tracker.Persistence.Issue> Rows =
    [
        IssueRows.Of(Edit("banana", new DateOnly(2026, 9, 1), 3), 2, Second),
        IssueRows.Of(Edit("Cherry", null, null), 100, First),
        IssueRows.Of(Edit("apple", new DateOnly(2026, 8, 1), 8), 11, Second),
    ];

    private static IssueEdit Edit(string title, DateOnly? due, double? estimate) =>
        new(title, null, [], Priority.MEDIUM, estimate, null, null, due, null, null);

    [TestCase(null, new long[] { 100, 11, 2 })]
    [TestCase("unknown", new long[] { 100, 11, 2 })]
    [TestCase("key", new long[] { 2, 11, 100 })]
    [TestCase("title", new long[] { 11, 2, 100 })]
    [TestCase("status", new long[] { 100, 2, 11 })]
    [TestCase("dueDate", new long[] { 11, 2, 100 })]
    [TestCase("estimateHours", new long[] { 2, 11, 100 })]
    public void Should_OrderTheRows_When_ASortIsAsked(string? sort, long[] expected) =>
        Assert.That(
            IssueSort.Apply(Rows, sort, status => status == First ? 0 : 1).Select(row => row.KeySeq), Is.EqualTo(expected));
}

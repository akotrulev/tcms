using Tcms.Http.Contract;
using Tcms.Tracker.Issues;
using Tcms.Tracker.Releases.Findings;
using IssueRow = Tcms.Tracker.Persistence.Issue;

namespace Tcms.Tracker.UnitTests.Releases.Findings;

/// <summary>Plan 046 §2: the words a title is matched by, and the order, once-each and cap of the similar issues.</summary>
[TestFixture]
public sealed class SimilarReaderTests
{
    private static IssueRow Issue(int number)
    {
        var id = new Guid($"01900000-0000-7000-8000-{number:D12}");
        var edit = new IssueEdit($"Issue {number}", null, [], Priority.MEDIUM, null, null, null, null, null);
        return IssueRow.Create(
            id, id, id, $"FI-{number}", number, id, id, null, edit, IssuePlacement.None, false, id, null,
            DateTimeOffset.UnixEpoch);
    }

    private static IReadOnlyList<(string Key, SimilarReason Reason)> Ranked(
        int[] sameSource, int[] reporter, int[] byTitle) =>
        SimilarReader.Ranked(
                sameSource.Select(Issue).ToList(), reporter.Select(Issue).ToList(), byTitle.Select(Issue).ToList())
            .Select(found => (found.Issue.IssueKey, found.Reason))
            .ToList();

    [TestCase("Refund above the limit", "Refund | above | the | limit")]
    [TestCase("Is it on a UI", null)]
    [TestCase("", null)]
    [TestCase("a & | ! ( ) :* 'refund", "refund")]
    [TestCase("Total:45.00<->EUR's 512", "Total | EUR | 512")]
    [TestCase("Total total TOTAL", "Total")]
    [TestCase("Überweisung prüft", "Überweisung | prüft")]
    public void Should_AskForAnyWordOfThreeLettersOrDigits_When_ATitleIsMatched(string title, string? query) =>
        Assert.That(SimilarReader.QueryOf(title), Is.EqualTo(query));

    [Test]
    public void Should_ListSameSourceThenReporterThenTitle_When_EachFindsOne() =>
        Assert.That(
            Ranked([1], [2], [3]),
            Is.EqualTo(new[]
            {
                ("FI-1", SimilarReason.SAME_SOURCE), ("FI-2", SimilarReason.REPORTER), ("FI-3", SimilarReason.TITLE),
            }));

    [Test]
    public void Should_ListAnIssueOnceUnderItsFirstReason_When_TwoFindIt() =>
        Assert.That(
            Ranked([1], [1], [1, 2]),
            Is.EqualTo(new[] { ("FI-1", SimilarReason.SAME_SOURCE), ("FI-2", SimilarReason.TITLE) }));

    [Test]
    public void Should_ListFive_When_MoreAreFound() =>
        Assert.That(
            Ranked([1, 2], [3], [4, 5, 6, 7]).Select(found => found.Key),
            Is.EqualTo(new[] { "FI-1", "FI-2", "FI-3", "FI-4", "FI-5" }));
}

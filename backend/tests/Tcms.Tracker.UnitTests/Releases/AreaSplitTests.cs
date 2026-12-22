using Tcms.Tracker.Releases;

namespace Tcms.Tracker.UnitTests.Releases;

/// <summary>Plan 041 §2's split table: which part of its area each issue goes to.</summary>
[TestFixture]
public sealed class AreaSplitTests
{
    private const int Limit = 9;

    private static List<SplitIssue> Loose(int count) =>
        Enumerable.Range(1, count).Select(number => new SplitIssue(number, null, null)).ToList();

    /// <summary>Runs of one parent each, in the order given; a parent of 0 is no parent at all.</summary>
    private static List<SplitIssue> Runs(params (int Parent, int Count)[] runs)
    {
        var number = 0;
        return runs
            .SelectMany(run => Enumerable.Range(0, run.Count)
                .Select(_ => new SplitIssue(++number, null, run.Parent == 0 ? null : run.Parent)))
            .ToList();
    }

    private static int[] SizesOf(IReadOnlyDictionary<long, short> parts) =>
        parts.Values.GroupBy(part => part).OrderBy(part => part.Key).Select(part => part.Count()).ToArray();

    private static long[] NumbersIn(IReadOnlyDictionary<long, short> parts, short part) =>
        parts.Where(entry => entry.Value == part).Select(entry => entry.Key).Order().ToArray();

    [Test]
    public void Should_FillNineThenThree_When_TwelveIssuesHaveNoParent()
    {
        var parts = AreaSplit.Of(Loose(12), Limit);

        Assert.That(SizesOf(parts), Is.EqualTo(new[] { 9, 3 }));
    }

    [Test]
    public void Should_StartTheNextPart_When_ARunFitsOnlyAnEmptyOne()
    {
        var parts = AreaSplit.Of(Runs((100, 5), (200, 5), (0, 2)), Limit);

        Assert.That(SizesOf(parts), Is.EqualTo(new[] { 5, 7 }));
    }

    [Test]
    public void Should_FillTheCurrentPartAndGoOn_When_ARunIsLargerThanAPart()
    {
        var parts = AreaSplit.Of(Runs((100, 4), (200, 11)), Limit);

        Assert.That(SizesOf(parts), Is.EqualTo(new[] { 9, 6 }));
    }

    [TestCase(9, 9)]
    [TestCase(30, null)]
    public void Should_KeepOnePart_When_TheAreaIsNotOverTheLimit(int count, int? limit)
    {
        var parts = AreaSplit.Of(Loose(count), limit);

        Assert.That(SizesOf(parts), Is.EqualTo(new[] { count }));
    }

    [TestCase(10, 9, new[] { 9, 1 })]
    [TestCase(19, 9, new[] { 9, 9, 1 })]
    [TestCase(3, 1, new[] { 1, 1, 1 })]
    [TestCase(101, 100, new[] { 100, 1 })]
    public void Should_FillEveryPartButTheLast_When_TheAreaIsOverTheLimit(int count, int limit, int[] sizes)
    {
        var parts = AreaSplit.Of(Loose(count), limit);

        Assert.That(SizesOf(parts), Is.EqualTo(sizes));
    }

    [Test]
    public void Should_OrderByAudienceThenParentThenNumberWithNoneLast_When_Splitting()
    {
        SplitIssue[] issues =
        [
            new(1, null, null),
            new(2, 1, 50),
            new(3, 0, null),
            new(4, 0, 60),
            new(5, 0, 50),
        ];

        var parts = AreaSplit.Of(issues, 1);

        Assert.That(
            parts.OrderBy(entry => entry.Value).Select(entry => entry.Key),
            Is.EqualTo(new long[] { 5, 4, 3, 2, 1 }));
    }

    [Test]
    public void Should_EndTheRun_When_TheAudienceChangesUnderOneParent()
    {
        var issues = Enumerable.Range(1, 5).Select(number => new SplitIssue(number, 0, 50))
            .Concat(Enumerable.Range(6, 5).Select(number => new SplitIssue(number, 1, 50)))
            .ToList();

        var parts = AreaSplit.Of(issues, Limit);

        Assert.That(SizesOf(parts), Is.EqualTo(new[] { 5, 5 }));
    }

    [Test]
    public void Should_KeepAStoryTogether_When_ItFitsAPart()
    {
        var parts = AreaSplit.Of(Runs((100, 8), (200, 3), (300, 6)), Limit);

        Assert.That(NumbersIn(parts, 2), Is.EqualTo(Enumerable.Range(9, 9).Select(number => (long)number)));
    }

    [Test]
    public void Should_NumberNoPart_When_TheAreaIsEmpty() => Assert.That(AreaSplit.Of([], Limit), Is.Empty);
}

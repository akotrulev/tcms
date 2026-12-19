using Tcms.Http.Contract;
using Tcms.Tracker.Issues;

namespace Tcms.Tracker.UnitTests.Issues;

/// <summary>The one reader and writer of <c>issue.acceptance_criteria</c>.</summary>
[TestFixture]
public sealed class CriteriaColumnTests
{
    private static readonly Guid Id = new("2f000000-0000-4000-8000-0000000000c1");

    [Test]
    public void Should_ReadBackWhatItWrote_When_TheColumnHoldsCriteria()
    {
        var stored = CriteriaColumn.ToJson([new AcceptanceCriteria(true, Id, 0, "It signs in")]);

        var read = CriteriaColumn.Parse(stored);

        Assert.That(read.Select(c => (c.Id, c.Text, c.Done, c.Position)), Is.EqualTo(new[] { (Id, "It signs in", true, 0) }));
    }

    [TestCase(null)]
    [TestCase("  ")]
    [TestCase("null")]
    [TestCase("[]")]
    public void Should_ReadNoCriteria_When_TheColumnHoldsNone(string? stored) =>
        Assert.That(CriteriaColumn.Parse(stored), Is.Empty);

    [Test]
    public void Should_Throw_When_TheColumnHoldsAnotherShape() =>
        Assert.Throws<InvalidOperationException>(() => CriteriaColumn.Parse("""{"text":"x"}"""));
}

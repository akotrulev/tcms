using Tcms.Time.Persistence;

namespace Tcms.Time.UnitTests;

[TestFixture]
public sealed class RollupViewsTests
{
    private static readonly Guid Company = new("00000000-0000-0000-0000-0000000000c1");
    private static readonly Guid Project = new("00000000-0000-0000-0000-0000000000a1");
    private static readonly Guid Epic = new("00000000-0000-0000-0000-000000000100");
    private static readonly Guid Over = new("00000000-0000-0000-0000-000000000118");
    private static readonly Guid Unestimated = new("00000000-0000-0000-0000-000000000120");

    private static IssueSubject Subject(Guid id, string key, decimal? estimate) =>
        new(id, key, key, "EPIC", Project, "Storefront", estimate);

    private static IssueTimeRollup Row(Guid issueId, decimal approved, decimal pending)
    {
        var row = IssueTimeRollup.Of(issueId, Company);
        row.Restate(Project, approved, pending, DateTimeOffset.UnixEpoch);
        return row;
    }

    [Test]
    public void Should_AnswerZeroHoursAndNoEstimate_When_NothingWasLoggedOrEstimated()
    {
        var view = RollupViews.Of(Subject(Over, "RUP-1", null), stored: null);

        Assert.Multiple(() =>
        {
            Assert.That(view.EstimateHours, Is.Null);
            Assert.That(view.ApprovedHours, Is.Zero);
            Assert.That(view.PendingHours, Is.Zero);
        });
    }

    [Test]
    public void Should_KeepPendingApartFromApproved_When_AnIssueHasBoth()
    {
        var view = RollupViews.Of(Subject(Over, "RUP-1", 16m), Row(Over, 6m, 4m));

        Assert.Multiple(() =>
        {
            Assert.That(view.EstimateHours, Is.EqualTo(16.0));
            Assert.That(view.ApprovedHours, Is.EqualTo(6.0));
            Assert.That(view.PendingHours, Is.EqualTo(4.0));
        });
    }

    [Test]
    public void Should_TotalTheEpicWithItsChildren_When_BothCarryHours()
    {
        var view = RollupViews.Epic(
            Subject(Epic, "RUP-100", 1m),
            [new EpicChildFact(Over, "RUP-118", "Over", 8m), new EpicChildFact(Unestimated, "RUP-120", "Open", null)],
            new Dictionary<Guid, IssueTimeRollup>
            {
                [Epic] = Row(Epic, 2m, 1m),
                [Over] = Row(Over, 9m, 0.5m),
                [Unestimated] = Row(Unestimated, 5m, 0m),
            });

        Assert.Multiple(() =>
        {
            Assert.That(view.EstimateHours, Is.EqualTo(9.0));
            Assert.That(view.ApprovedHours, Is.EqualTo(16.0));
            Assert.That(view.PendingHours, Is.EqualTo(1.5));
            Assert.That(view.Children.Select(child => child.OverEstimate), Is.EqualTo(new[] { true, false }));
        });
    }

    [Test]
    public void Should_AnswerZeroes_When_NeitherTheEpicNorItsChildHasARow()
    {
        var view = RollupViews.Epic(
            Subject(Epic, "RUP-100", null),
            [new EpicChildFact(Over, "RUP-118", "Untouched", 8m)],
            new Dictionary<Guid, IssueTimeRollup>());

        Assert.Multiple(() =>
        {
            Assert.That(view.ApprovedHours, Is.Zero);
            Assert.That(view.EstimateHours, Is.EqualTo(8.0));
            Assert.That(view.Children.Select(child => child.OverEstimate), Is.EqualTo(new[] { false }));
        });
    }
}

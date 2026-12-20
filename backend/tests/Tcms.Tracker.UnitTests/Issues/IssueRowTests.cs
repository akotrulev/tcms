using Tcms.Http.Contract;
using Tcms.Tracker.Issues;

namespace Tcms.Tracker.UnitTests.Issues;

/// <summary>The entity's writers: what a create, an edit and a delete leave on the row.</summary>
[TestFixture]
public sealed class IssueRowTests
{
    private static readonly Guid Actor = new("2f000000-0000-4000-8000-00000000000c");

    private static IssueEdit Edit(double? estimate = null) =>
        new("Title", null, [], Priority.HIGH, estimate, null, null, null, null);

    [TestCase(1.005, "1.01")]
    [TestCase(2.344, "2.34")]
    public void Should_KeepTwoDecimalsRoundingHalfUp_When_AnEstimateIsStored(double hours, string stored) =>
        Assert.That(
            IssueRows.Of(Edit(hours)).EstimateHours,
            Is.EqualTo(decimal.Parse(stored, System.Globalization.CultureInfo.InvariantCulture)));

    [Test]
    public void Should_StoreNoEstimate_When_NoneWasGiven() => Assert.That(IssueRows.Of(Edit()).EstimateHours, Is.Null);

    [Test]
    public void Should_StartUnversionedAndUnranked_When_Created()
    {
        var row = IssueRows.Of(Edit());

        Assert.That((row.LockVersion, row.Rank, row.Priority), Is.EqualTo((0L, 0m, "HIGH")));
    }

    [Test]
    public void Should_MoveTheLockVersionOnce_When_Edited()
    {
        var row = IssueRows.Of(Edit());

        row.ApplyEdit(Edit(), IssuePlacement.None, null, "https://example.test/pull/1", true, Actor, IssueRows.Filed.AddHours(1));

        Assert.That(
            (row.LockVersion, row.PrUrl, row.AgentEligible, row.UpdatedBy),
            Is.EqualTo((1L, (string?)"https://example.test/pull/1", true, (Guid?)Actor)));
    }

    [Test]
    public void Should_KeepTheRowAndDateTheDeletion_When_SoftDeleted()
    {
        var row = IssueRows.Of(Edit());

        row.SoftDelete(Actor, IssueRows.Filed.AddDays(1));

        Assert.That((row.LockVersion, row.DeletedAt), Is.EqualTo((1L, (DateTime?)IssueRows.Filed.AddDays(1).UtcDateTime)));
    }

    private static readonly Guid Stack = new("2f000000-0000-4000-8000-0000000000e1");
    private static readonly Guid Release = new("2f000000-0000-4000-8000-0000000000e2");
    private static readonly Guid NextRelease = new("2f000000-0000-4000-8000-0000000000e3");

    [Test]
    public void Should_StampTheMomentTheWorkWentIn_When_PlacedIn()
    {
        var row = IssueRows.Of(Edit());
        var at = IssueRows.Filed.AddHours(2);

        row.Place(new IssuePlacement(Stack, Release, true), Actor, at);

        Assert.That(
            (row.StackId, row.ReleaseId, row.ReleaseIncludedAt, row.LockVersion, row.UpdatedBy),
            Is.EqualTo(((Guid?)Stack, (Guid?)Release, (DateTime?)at.UtcDateTime, 1L, (Guid?)Actor)));
    }

    [Test]
    public void Should_KeepTheFirstStamp_When_PlacedInTheSameReleaseAgain()
    {
        var row = IssueRows.Of(Edit());
        row.Place(new IssuePlacement(Stack, Release, true), Actor, IssueRows.Filed.AddHours(2));

        row.Place(new IssuePlacement(Stack, Release, true), Actor, IssueRows.Filed.AddHours(9));

        Assert.That(row.ReleaseIncludedAt, Is.EqualTo(IssueRows.Filed.AddHours(2).UtcDateTime));
    }

    [Test]
    public void Should_RestampTheMoment_When_TheWorkMovesInToAnotherRelease()
    {
        var row = IssueRows.Of(Edit());
        row.Place(new IssuePlacement(Stack, Release, true), Actor, IssueRows.Filed.AddHours(2));

        row.Place(new IssuePlacement(Stack, NextRelease, true), Actor, IssueRows.Filed.AddHours(9));

        Assert.That(row.ReleaseIncludedAt, Is.EqualTo(IssueRows.Filed.AddHours(9).UtcDateTime));
    }

    [Test]
    public void Should_ClearTheMoment_When_TheWorkIsPlacedOutOfTheRelease()
    {
        var row = IssueRows.Of(Edit());
        row.Place(new IssuePlacement(Stack, Release, true), Actor, IssueRows.Filed.AddHours(2));

        row.Place(new IssuePlacement(Stack, Release, false), Actor, IssueRows.Filed.AddHours(3));

        Assert.That((row.ReleaseId, row.ReleaseIncludedAt), Is.EqualTo(((Guid?)Release, (DateTime?)null)));
    }

    [Test]
    public void Should_HoldNoMoment_When_IncludedIsAskedOfAPlacementWithNoRelease()
    {
        var row = IssueRows.Of(Edit());

        row.Place(new IssuePlacement(Stack, null, true), Actor, IssueRows.Filed.AddHours(2));

        Assert.That(row.ReleaseIncludedAt, Is.Null);
    }

    [Test]
    public void Should_FileTheIssueWhereItWasPlaced_When_CreatedWithAPlacement()
    {
        var row = IssueRows.Of(Edit(), placement: new IssuePlacement(Stack, Release, false));

        Assert.That((row.StackId, row.ReleaseId, row.ReleaseIncludedAt), Is.EqualTo(((Guid?)Stack, (Guid?)Release, (DateTime?)null)));
    }
}

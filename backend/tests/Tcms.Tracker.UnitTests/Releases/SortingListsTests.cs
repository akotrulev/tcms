using Tcms.Http.Contract;
using Tcms.Tracker.Releases;

namespace Tcms.Tracker.UnitTests.Releases;

/// <summary>A release's contents group by live Area and Audience values, in their lists' order.</summary>
[TestFixture]
public sealed class SortingListsTests
{
    private static readonly Guid Payments = new("11111111-1111-1111-1111-111111111111");
    private static readonly Guid Checkout = new("22222222-2222-2222-2222-222222222222");
    private static readonly Guid Retired = new("33333333-3333-3333-3333-333333333333");

    private static readonly SortingLists Lists = SortingLists.Of(
    [
        new ClassificationDimension(
            ClassificationDimensionAppliesTo.BOTH,
            ClassificationDimensionCardinality.SINGLE,
            false,
            Guid.Empty,
            "area",
            true,
            "Area",
            [
                new ClassificationValue(null, Checkout, "Checkout", null, "checkout"),
                new ClassificationValue(null, Payments, "Payments", null, "payments"),
            ]),
    ]);

    [Test]
    public void Should_KeepTheListsOrder_When_AreasAreRead() =>
        Assert.That(Lists.Areas.Select(area => area.Name), Is.EqualTo(new[] { "Checkout", "Payments" }));

    [Test]
    public void Should_GiveThePlaceInTheList_When_TheAreaIsLive() => Assert.That(Lists.AreaPosition(Payments), Is.EqualTo(1));

    [Test]
    public void Should_ReadNoArea_When_TheValueIsRetired() => Assert.That(Lists.LiveArea(Retired), Is.Null);

    [Test]
    public void Should_KeepTheArea_When_TheValueIsLive() => Assert.That(Lists.LiveArea(Checkout), Is.EqualTo(Checkout));

    [Test]
    public void Should_ReadNoAudience_When_TheProjectHasNoAudienceList() => Assert.That(Lists.LiveAudience(Checkout), Is.Null);
}

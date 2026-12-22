using System.Net;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Cut;

/// <summary>Who tests which area of a cut release, and in which part (spec, AC11 and AC13).</summary>
public sealed class ReleaseAreaTests : AreaTest
{
    [Test, Category("AC11"), Category("AC17"), Category("TP-029")]
    public async Task Should_GiveTheAreaToTheMember_And_RefuseEveryoneElse_When_AnOwnerIsSet()
    {
        var shop = await ShopAsync();
        var release = shop.Backend.Release;
        var take = AreaBodies.Area(Payments, 1, World.Member.Id, null);

        var whileOpen = await MemberAreas.SetAreaRawAsync(release, take, Cancellation);
        await ManagerAreas.CutAsShownAsync(release, Cancellation);
        var taken = await MemberAreas.SetAreaAsync(release, take, Cancellation);
        var noGrantOwner = await MemberAreas.SetAreaRawAsync(
            release, AreaBodies.Area(Payments, 1, World.NoGrant.Id, null), Cancellation);
        var otherCompanyOwner = await MemberAreas.SetAreaRawAsync(
            release, AreaBodies.Area(Payments, 1, World.Outsider.Id, null), Cancellation);
        var noGrantCaller = await AreasAs(World.NoGrant).SetAreaRawAsync(release, take, Cancellation);
        var otherCompanyCaller = await AreasAs(World.Outsider).SetAreaRawAsync(release, take, Cancellation);

        var contents = await ManagerAreas.ContentsAsync(release, Cancellation);
        Assert.Multiple(() =>
        {
            AreaRefusal.AssertProblem(whileOpen, HttpStatusCode.UnprocessableEntity, "release-not-cut");
            Assert.That(taken.AreaId, Is.EqualTo(Payments));
            Assert.That(taken.Part, Is.EqualTo(1));
            Assert.That(taken.Owner?.Id, Is.EqualTo(World.Member.Id));
            AreaRefusal.AssertInvalid(noGrantOwner, "ownerId");
            AreaRefusal.AssertInvalid(otherCompanyOwner, "ownerId");
            Assert.That(noGrantCaller.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), noGrantCaller.Content);
            Assert.That(otherCompanyCaller.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), otherCompanyCaller.Content);
            Assert.That(AreaOf(contents, Payments, 1).Owner?.Id, Is.EqualTo(World.Member.Id), "the Payments owner");
            Assert.That(AreaOf(contents, Checkout, 1).Owner, Is.Null, "the Checkout owner");
        });
    }

    [Test, Category("AC11"), Category("TP-030")]
    public async Task Should_ShowNoOwner_When_TheMemberClearsIt()
    {
        var shop = await ShopAsync();
        var release = shop.Backend.Release;
        await ManagerAreas.CutAsShownAsync(release, Cancellation);
        var taken = await MemberAreas.SetAreaAsync(release, AreaBodies.Area(Payments, 1, World.Member.Id, null), Cancellation);

        var cleared = await MemberAreas.SetAreaAsync(release, AreaBodies.Area(Payments, 1, null, null), Cancellation);

        var contents = await ManagerAreas.ContentsAsync(release, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(taken.Owner?.Id, Is.EqualTo(World.Member.Id));
            Assert.That(cleared.Owner, Is.Null);
            Assert.That(AreaOf(contents, Payments, 1).Owner, Is.Null);
        });
    }

    [Test, Category("AC13"), Category("TP-031")]
    public async Task Should_KeepAPartNameOfUpTo60Characters_When_TheMemberNamesAPart()
    {
        var shop = await ShopAsync();
        var release = shop.Backend.Release;
        var sixty = new string('n', 60);
        await ManagerAreas.CutAsShownAsync(release, Cancellation);

        var one = await MemberAreas.SetAreaAsync(release, AreaBodies.Area(Checkout, 1, null, "a"), Cancellation);
        var kept = await MemberAreas.SetAreaAsync(release, AreaBodies.Area(Checkout, 1, null, sixty), Cancellation);
        var tooLong = await MemberAreas.SetAreaRawAsync(
            release, AreaBodies.Area(Checkout, 1, null, new string('n', 61)), Cancellation);
        var empty = await MemberAreas.SetAreaRawAsync(release, AreaBodies.Area(Checkout, 1, null, string.Empty), Cancellation);
        var named = await ManagerAreas.ContentsAsync(release, Cancellation);
        var cleared = await MemberAreas.SetAreaAsync(release, AreaBodies.Area(Checkout, 1, null, null), Cancellation);
        var unnamed = await ManagerAreas.ContentsAsync(release, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(one.Name, Is.EqualTo("a"));
            Assert.That(kept.Name, Is.EqualTo(sixty));
            AreaRefusal.AssertInvalid(tooLong, "name");
            AreaRefusal.AssertInvalid(empty, "name");
            Assert.That(AreaOf(named, Checkout, 1).Name, Is.EqualTo(sixty), "the name after the refusals");
            Assert.That(cleared.Name, Is.Null);
            Assert.That(AreaOf(unnamed, Checkout, 1).Name, Is.Null);
        });
    }

    [Test, Category("AC13"), Category("TP-032")]
    public async Task Should_MoveIssuesBetweenParts_And_DropAnEmptiedPartWithItsNameAndOwner()
    {
        var shop = await PartsShopAsync();
        var release = shop.Backend.Release;
        await ManagerAreas.CutAsShownAsync(release, Cancellation);
        var cut = await ManagerAreas.ContentsAsync(release, Cancellation);
        await MemberAreas.SetAreaAsync(release, AreaBodies.Area(Checkout, 2, World.Manager.Id, "Edge cases"), Cancellation);

        var toSecond = await MemberAreas.MovePartAsync(release, shop.Checkout[0], 2, Cancellation);
        var toThird = await MemberAreas.MovePartAsync(release, shop.Checkout[1], 3, Cancellation);
        var gap = await MemberAreas.MovePartRawAsync(release, shop.Checkout[2], 5, Cancellation);
        var underStory = await MemberAreas.MovePartRawAsync(release, shop.Subtask, 2, Cancellation);
        var movedOn = await MemberAreas.MovePartRawAsync(release, shop.Targeting, 2, Cancellation);
        var afterRefusals = await ManagerAreas.ContentsAsync(release, Cancellation);
        await MemberAreas.SetAreaAsync(release, AreaBodies.Area(Checkout, 3, World.Member.Id, "Overflow"), Cancellation);
        var emptied = await MemberAreas.MovePartAsync(release, shop.Checkout[1], 1, Cancellation);
        var again = await MemberAreas.MovePartAsync(release, shop.Checkout[1], 3, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(PartSizes(cut, Checkout), Is.EqualTo(new[] { 9, 3 }), "as cut");
            Assert.That(PartSizes(toSecond, Checkout), Is.EqualTo(new[] { 8, 4 }), "one moved to part 2");
            Assert.That(PartSizes(toThird, Checkout), Is.EqualTo(new[] { 7, 4, 1 }), "one moved to a new part 3");
            Assert.That(PartsOf(toThird, Checkout), Is.EqualTo(new[] { 1, 2, 3 }));
            Assert.That(AreaOf(toThird, Checkout, 3).Owner, Is.Null);
            Assert.That(AreaOf(toThird, Checkout, 3).Name, Is.Null);
            AreaRefusal.AssertInvalid(gap, "part");
            AreaRefusal.AssertProblem(underStory, HttpStatusCode.UnprocessableEntity, "not-a-release-issue");
            Assert.That(movedOn.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), movedOn.Content);
            Assert.That(PartSizes(afterRefusals, Checkout), Is.EqualTo(new[] { 7, 4, 1 }), "after the refusals");
            Assert.That(PartSizes(emptied, Checkout), Is.EqualTo(new[] { 8, 4 }), "part 3 emptied");
            Assert.That(PartsOf(emptied, Checkout), Is.EqualTo(new[] { 1, 2 }));
            Assert.That(AreaOf(emptied, Checkout, 2).Name, Is.EqualTo("Edge cases"));
            Assert.That(AreaOf(emptied, Checkout, 2).Owner?.Id, Is.EqualTo(World.Manager.Id));
            Assert.That(AreaOf(again, Checkout, 3).Name, Is.Null, "a part made again has no name");
            Assert.That(AreaOf(again, Checkout, 3).Owner, Is.Null, "a part made again has no owner");
        });
    }
}

using Tcms.Http.Contract;
using Tcms.Repository.Cases;
using static Tcms.Repository.UnitTests.Cases.CaseEditFixtures;

namespace Tcms.Repository.UnitTests.Cases;

/// <summary>The content hash that decides whether a save is a new version: a change in authored content moves it, and nothing else does.</summary>
[TestFixture]
public sealed class CaseVersionsTests
{
    private static CaseEdit Edit(CaseRequest request) => ValidOf(request).Edit;

    [Test]
    public void Should_NumberTheFirstVersionOne_When_ACaseIsCreated()
    {
        var initial = CaseVersions.Initial(Edit(Request()));

        Assert.Multiple(() =>
        {
            Assert.That(initial.VersionNo, Is.EqualTo(1));
            Assert.That(initial.IsNew, Is.True);
            Assert.That(initial.ContentHash, Is.EqualTo(CaseVersions.Hash(Edit(Request() with { Tags = [] }))));
        });
    }

    [Test]
    public void Should_HashTheSameEditTwiceAlike_When_NothingChanged()
    {
        var first = Edit(Request());
        var second = Edit(Request());

        Assert.That(CaseVersions.Hash(first), Is.EqualTo(CaseVersions.Hash(second)));
    }

    [Test]
    public void Should_BeSixtyFourLowercaseHexCharacters_When_ItIsASha256() =>
        Assert.That(CaseVersions.Hash(Edit(Request())), Does.Match("^[0-9a-f]{64}$"));

    [Test]
    public void Should_MoveTheHash_When_TheChangeCommentDiffers() =>
        Assert.That(CaseVersions.Hash(Edit(Request() with { ChangeComment = "fix" })), Is.Not.EqualTo(CaseVersions.Hash(Edit(Request()))));

    [Test]
    public void Should_MoveTheHash_When_AStepIsAdded() =>
        Assert.That(CaseVersions.Hash(Edit(Request(StepFormat.STRUCTURED, Step(null, "Open it")))), Is.Not.EqualTo(CaseVersions.Hash(Edit(Request()))));

    [Test]
    public void Should_NotMoveTheHash_When_OnlyTheTagsDiffer() =>
        Assert.That(CaseVersions.Hash(Edit(Request() with { Tags = ["sprint-42"] })), Is.EqualTo(CaseVersions.Hash(Edit(Request()))));

    [Test]
    public void Should_MoveTheHash_When_TheOrderOfTheStepsChanges()
    {
        var forwards = Edit(Request(StepFormat.STRUCTURED, Step(null, "One"), Step(null, "Two")));
        var backwards = Edit(Request(StepFormat.STRUCTURED, Step(null, "Two"), Step(null, "One")));

        Assert.That(CaseVersions.Hash(forwards), Is.Not.EqualTo(CaseVersions.Hash(backwards)));
    }
}

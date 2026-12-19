using Tcms.Documentation.Pages;
using DocBlockRow = Tcms.Documentation.Persistence.DocBlock;
using static Tcms.Documentation.UnitTests.Pages.PageBodies;

namespace Tcms.Documentation.UnitTests.Pages;

/// <summary>What a version holds and when two are the same version.</summary>
[TestFixture]
public sealed class PageSnapshotTests
{
    [Test]
    public void Should_LeaveRowsAndTheFileOut_When_ABlockHasNeither()
    {
        var snapshot = PageSnapshot.Of("Doc", [Stored(1)]);

        Assert.Multiple(() =>
        {
            Assert.That(snapshot.Json, Does.Not.Contain("rows"));
            Assert.That(snapshot.Json, Does.Not.Contain("attachmentId"));
            Assert.That(snapshot.Json, Does.Contain("\"level\":null"));
        });
    }

    [Test]
    public void Should_HashTheSame_When_TheRowsArriveInAnotherOrder() =>
        Assert.That(
            PageSnapshot.Of("Doc", [Stored(2, position: 1), Stored(1)]).Hash,
            Is.EqualTo(PageSnapshot.Of("Doc", [Stored(1), Stored(2, position: 1)]).Hash));

    [TestCase("Doc", "Other body")]
    [TestCase("Another title", "Body")]
    public void Should_HashDifferently_When_TheTitleOrABlockChanges(string title, string text) =>
        Assert.That(PageSnapshot.Of(title, [Stored(1, text: text)]).Hash, Is.Not.EqualTo(PageSnapshot.Of("Doc", [Stored(1)]).Hash));

    [Test]
    public void Should_CarryTheCells_When_ABlockIsATable()
    {
        var content = new BlockContent("Limits", Level: null, Rows: [["Tier"], ["Basic"]], AttachmentId: null);
        var table = DocBlockRow.Create(Id(1), Id(900), Id(800), 0, "table", content.ToColumn());

        Assert.That(PageSnapshot.Of("Doc", [table]).Json, Does.Contain("""[["Tier"],["Basic"]]"""));
    }
}

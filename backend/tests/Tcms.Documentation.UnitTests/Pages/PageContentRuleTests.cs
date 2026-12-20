using Tcms.Documentation.Pages;
using static Tcms.Documentation.UnitTests.Pages.PageBodies;

namespace Tcms.Documentation.UnitTests.Pages;

/// <summary>The rules <see cref="PageContent"/> holds a submitted page to, over a create.</summary>
[TestFixture]
public sealed class PageContentRuleTests
{
    private static IEnumerable<TestCaseData> Refused()
    {
        yield return Case(Page(Block()) with { Title = null }, "title", "no title");
        yield return Case(Page(Block()) with { Title = "   " }, "title", "a blank title");
        yield return Case(Page(Block()) with { Title = new string('t', 201) }, "title", "an over-long title");
        yield return Case(Page(Block()) with { ParentId = Id(1) }, "parentId", "a parent that is not live");
        yield return Case(Page([.. Enumerable.Repeat(Block(), 501)]), "blocks", "too many blocks");
        yield return Case(Page([null]), "blocks[0]", "a missing block");
        yield return Case(Page(Block(type: null)), "blocks[0].blockType", "no type");
        yield return Case(Page(Block(type: "hedaing")), "blocks[0].blockType", "an unknown type");
        yield return Case(Page(Block(text: null)), "blocks[0].text", "no text");
        yield return Case(Page(Block(text: new string('x', 20_001))), "blocks[0].text", "over-long text");
        yield return Case(Page(Block("heading")), "blocks[0].level", "a heading with no depth");
        yield return Case(Page(Block("heading", level: 7)), "blocks[0].level", "a heading too deep");
        yield return Case(Page(Block("heading", level: 0)), "blocks[0].level", "a heading too shallow");
        yield return Case(Page(Block("list", level: 7)), "blocks[0].level", "a bullet too deep");
        yield return Case(Page(Block(level: 2)), "blocks[0].level", "a paragraph with a depth");
        yield return Case(Page(Block() with { Rows = [["a"]] }), "blocks[0].rows", "rows on a paragraph");
        yield return Case(Page(Block("table")), "blocks[0].rows", "a table with no rows");
        yield return Case(Page(Table()), "blocks[0].rows", "a table with an empty array");
        yield return Case(Page(Table([.. Enumerable.Repeat<IReadOnlyList<string?>>(["a"], 101)])), "blocks[0].rows", "too many rows");
        yield return Case(Page(Table(rows: [null])), "blocks[0].rows[0]", "a missing header");
        yield return Case(Page(Table(rows: [[]])), "blocks[0].rows[0]", "an empty header");
        yield return Case(Page(Table(rows: [[.. Enumerable.Repeat("c", 13)]])), "blocks[0].rows[0]", "too many columns");
        yield return Case(Page(Table(["a", "b"], ["1"])), "blocks[0].rows[1]", "a short row");
        yield return Case(Page(Table(["a"], null)), "blocks[0].rows[1]", "a missing row");
        yield return Case(Page(Table(["a"], [null])), "blocks[0].rows[1][0]", "a missing cell");
        yield return Case(Page(Table(["a"], [new string('x', 501)])), "blocks[0].rows[1][0]", "an over-long cell");
        yield return Case(Page(Block() with { AttachmentId = Id(1) }), "blocks[0].attachmentId", "a paragraph naming a file");
        yield return Case(Page(Block("image") with { AttachmentId = Id(1) }), "blocks[0].attachmentId", "an image on a new page");
        yield return Case(Page(Block(id: Id(1))), "blocks[0].id", "a block id on a new page");

        static TestCaseData Case(DocPageBody body, string field, string name) =>
            new TestCaseData(body, field).SetArgDisplayNames(name);
    }

    private static IEnumerable<TestCaseData> Accepted()
    {
        yield return Case(Page(), "no blocks");
        yield return Case(Page(Block(text: string.Empty)), "an empty paragraph");
        yield return Case(Page(Block("heading", level: 6)), "the deepest heading");
        yield return Case(Page(Block("list")), "a bullet with no depth");
        yield return Case(Page(Block(" CODE ")), "a type in another case");
        yield return Case(Page(Table(["a"], [string.Empty])), "an empty cell");
        yield return Case(Page(Block(text: new string('x', 20_000))), "text at the cap");

        static TestCaseData Case(DocPageBody body, string name) => new TestCaseData(body).SetArgDisplayNames(name);
    }

    [TestCaseSource(nameof(Refused))]
    public void Should_NameTheField_When_ThePageBreaksARule(object body, string field) =>
        Assert.That(FieldsOf(PageContent.ValidateCreate((DocPageBody)body, parentIsLive: false)), Is.EqualTo(new[] { field }));

    [TestCaseSource(nameof(Accepted))]
    public void Should_Accept_When_ThePageKeepsTheRules(object body) =>
        Assert.That(PageContent.ValidateCreate((DocPageBody)body, parentIsLive: false), Is.InstanceOf<PageCheck.Valid>());

    [Test]
    public void Should_TrimTheTitleAndKeepBlocksAbsent_When_NoneAreSent()
    {
        var check = PageContent.ValidateCreate(new DocPageBody("  Refunds ", ParentId: null, Blocks: null), parentIsLive: false);

        var valid = (PageCheck.Valid)check;
        Assert.Multiple(() =>
        {
            Assert.That(valid.Title, Is.EqualTo("Refunds"));
            Assert.That(valid.Blocks, Is.Null, "absent leaves the stored blocks alone; an empty array empties the page");
        });
    }

    [Test]
    public void Should_AcceptTheParent_When_ItIsALivePageOfTheProject() =>
        Assert.That(
            PageContent.ValidateCreate(Page() with { ParentId = Id(1) }, parentIsLive: true), Is.InstanceOf<PageCheck.Valid>());
}

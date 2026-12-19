using Tcms.Documentation.Pages;
using static Tcms.Documentation.UnitTests.Pages.PageBodies;

namespace Tcms.Documentation.UnitTests.Pages;

/// <summary>The block-identity rule: which submitted block is which stored one.</summary>
[TestFixture]
public sealed class PageContentIdentityTests
{
    private static readonly HashSet<Guid> OnThePage = [Id(1), Id(2)];

    [Test]
    public void Should_Refuse_When_AnIdIsNotOnThePage() =>
        Assert.That(FieldsOf(Edit(Page(Block(id: Id(3))))), Is.EqualTo(new[] { "blocks[0].id" }));

    [Test]
    public void Should_RefuseTheSecond_When_OneIdIsSentTwice() =>
        Assert.That(FieldsOf(Edit(Page(Block(id: Id(1)), Block(id: Id(1))))), Is.EqualTo(new[] { "blocks[1].id" }));

    [Test]
    public void Should_RefuseTheMove_When_AnotherParentIsSent() =>
        Assert.That(FieldsOf(Edit(Page() with { ParentId = Id(7) })), Is.EqualTo(new[] { "parentId" }));

    [Test]
    public void Should_Accept_When_TheCurrentParentIsSentBack() =>
        Assert.That(Edit(Page() with { ParentId = Id(9) }), Is.InstanceOf<PageCheck.Valid>());

    [Test]
    public void Should_AcceptTheImage_When_TheFileIsThePages()
    {
        var image = Block("image", "A wireframe") with { AttachmentId = Id(50) };

        Assert.That(Edit(Page(image)), Is.InstanceOf<PageCheck.Valid>());
    }

    [TestCase(null, "a wireframe", "blocks[0].attachmentId", Description = "no file")]
    [TestCase(51, "a wireframe", "blocks[0].attachmentId", Description = "another page's file")]
    [TestCase(50, "  ", "blocks[0].text", Description = "blank alt text")]
    public void Should_NameTheField_When_AnImageIsIncomplete(int? file, string alt, string field)
    {
        var image = Block("image", alt) with { AttachmentId = file is { } number ? Id(number) : null };

        Assert.That(FieldsOf(Edit(Page(image))), Is.EqualTo(new[] { field }));
    }

    [Test]
    public void Should_RewriteInPlaceAddAndRemove_When_AnEditIsReconciled()
    {
        DocBlockBody[] submitted = [Block(text: "Second", id: Id(2)), Block(text: "New")];
        var drafts = ((PageCheck.Valid)Edit(Page(submitted))).Blocks!;

        var plan = PageContent.Reconcile([Stored(1), Stored(2, position: 1)], drafts);

        Assert.Multiple(() =>
        {
            Assert.That(plan.Rewrites.Select(rewrite => (rewrite.Block.Id, rewrite.Position)), Is.EqualTo(new[] { (Id(2), 0) }));
            Assert.That(plan.Additions.Select(addition => addition.Position), Is.EqualTo(new[] { 1 }));
            Assert.That(plan.Removed.Select(block => block.Id), Is.EqualTo(new[] { Id(1) }));
        });
    }

    private static PageCheck Edit(DocPageBody body) =>
        PageContent.ValidateEdit(body, currentParentId: Id(9), OnThePage, new HashSet<Guid> { Id(50) });
}

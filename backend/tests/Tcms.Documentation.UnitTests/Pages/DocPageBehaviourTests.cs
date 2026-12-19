using Tcms.Documentation.Persistence;
using DocPageRow = Tcms.Documentation.Persistence.DocPage;
using static Tcms.Documentation.UnitTests.Pages.PageBodies;

namespace Tcms.Documentation.UnitTests.Pages;

/// <summary>What a page row is given at birth and what a write changes on it.</summary>
[TestFixture]
public sealed class DocPageBehaviourTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 19, 10, 0, 0, TimeSpan.Zero);

    [TestCase("Refund policy!", "refund-policy-3")]
    [TestCase("  --Ünicode--  ", "nicode-3")]
    [TestCase("???", "page-3")]
    public void Should_SlugTheTitle_When_APageIsCreated(string title, string slug) =>
        Assert.That(Create(title).Slug, Is.EqualTo(slug));

    [Test]
    public void Should_CutTheSlugAtSixtyWithNoTrailingHyphen_When_TheTitleIsLong() =>
        Assert.That(Create(new string('a', 59) + " tail").Slug, Is.EqualTo(new string('a', 59) + "-3"));

    [Test]
    public void Should_PathUnderTheParentByKeyNumber_When_APageHasOne() =>
        Assert.That(Create("Child", Create("Parent")).Path.ToString(), Is.EqualTo("d3.d3"));

    [Test]
    public void Should_BumpTheLockAndKeepThePath_When_APageIsRetitled()
    {
        var page = Create("Before");

        page.Retitle("After", Id(2), Now.AddMinutes(1));

        Assert.Multiple(() =>
        {
            Assert.That((page.Title, page.Path.ToString(), page.LockVersion), Is.EqualTo(("After", "d3", 1L)));
            Assert.That(page.UpdatedBy, Is.EqualTo(Id(2)));
        });
    }

    [Test]
    public void Should_BumpTheLockOncePerWrite_When_TheVersionAdvancesWithAnEdit()
    {
        var page = Create("Doc");

        page.ApplyStatus(DocPageStatuses.Published, Id(2), Now);
        page.AdvanceVersion();
        page.SoftDelete(Id(2), Now);

        Assert.That((page.LockVersion, page.CurrentVersionNo, page.DeletedAt), Is.EqualTo((2L, 2, (DateTime?)Now.UtcDateTime)));
    }

    [TestCase("published", "PUBLISHED")]
    [TestCase(" Draft ", "DRAFT")]
    [TestCase("ARCHIVED", "ARCHIVED")]
    [TestCase("RETIRED", null)]
    [TestCase(null, null)]
    public void Should_ReadAStatus_When_ItIsOneOfTheThree(string? submitted, string? stored) =>
        Assert.That(DocPageStatuses.Parse(submitted), Is.EqualTo(stored));

    [Test]
    public void Should_BumpTheLock_When_APageIsMadeAPlansDocumentAndReleased()
    {
        var page = Create("Doc");

        page.LinkTo("TEST_PLAN", Id(5), Id(2), Now);
        var linked = (page.SubjectType, page.SubjectId, page.LockVersion);
        page.UnlinkSubject(Id(3), Now.AddMinutes(1));

        Assert.Multiple(() =>
        {
            Assert.That(linked, Is.EqualTo(("TEST_PLAN", (Guid?)Id(5), 1L)));
            Assert.That((page.SubjectType, page.SubjectId, page.LockVersion), Is.EqualTo(((string?)null, (Guid?)null, 2L)));
            Assert.That(page.UpdatedBy, Is.EqualTo(Id(3)));
        });
    }

    [Test]
    public void Should_Throw_When_APageWithASubjectIsGivenAnother()
    {
        var page = Create("Doc");
        page.LinkTo("TEST_PLAN", Id(5), Id(2), Now);

        Assert.That(() => page.LinkTo("TEST_PLAN", Id(6), Id(2), Now), Throws.InvalidOperationException);
    }

    private static DocPageRow Create(string title, DocPageRow? parent = null) =>
        DocPageRow.Create(Id(1), Id(900), Id(700), Id(600), parent, "DOC-3", 3, title, Id(2), idempotencyKey: null, Now);
}

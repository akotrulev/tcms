using Tcms.Http.Contract;
using Tcms.Repository.Cases;

namespace Tcms.Repository.UnitTests.Cases;

[TestFixture]
public sealed class CaseQueryTests
{
    private static CaseQuery Query(
        string? q = null,
        IEnumerable<Guid>? ids = null,
        IEnumerable<string>? tags = null,
        IEnumerable<LifecycleStatus>? lifecycle = null,
        string? releaseVersion = null,
        int page = 0,
        int size = CaseQuery.DefaultSize) =>
        new(q, ids, null, null, null, null, null, lifecycle, null, null, null, tags, false, releaseVersion, page, size, null);

    [TestCase("TC-7", 7L)]
    [TestCase("tc-7", 7L)]
    [TestCase("tc_7", 7L)]
    [TestCase("TC7", 7L)]
    [TestCase("  TC-12  ", 12L)]
    public void Should_ReadTheKeySequence_When_TheTextIsACaseKey(string text, long expected)
    {
        Assert.That(Query(text).KeySeq, Is.EqualTo(expected));
    }

    [TestCase("refund")]
    [TestCase("TC-7 refund")]
    [TestCase("TC-")]
    [TestCase("ABC-7")]
    public void Should_ReadNoKey_When_TheTextIsFreeText(string text)
    {
        Assert.That(Query(text).KeySeq, Is.Null);
    }

    [Test]
    public void Should_MatchNoRow_When_TheKeyIsTooLargeForABigint()
    {
        Assert.That(Query("TC-99999999999999999999999999").KeySeq, Is.EqualTo(long.MinValue));
    }

    [Test]
    public void Should_BeFreeTextOnly_When_TheTextIsNotAKey()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Query("refund").HasFreeText, Is.True);
            Assert.That(Query("TC-7").HasFreeText, Is.False);
            Assert.That(Query(null).HasFreeText, Is.False);
        });
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void Should_TreatBlankAsAbsent_When_TheTextIsBlank(string? text)
    {
        Assert.That(Query(text).Q, Is.Null);
    }

    [Test]
    public void Should_DropBlankAndDuplicateTags_When_TagsAreGiven()
    {
        Assert.That(Query(tags: ["smoke", " smoke ", "", "slow"]).Tags, Is.EqualTo(new[] { "smoke", "slow" }));
    }

    [Test]
    public void Should_CapTheIdsAtThePageMaximum_When_MoreAreNamed()
    {
        Guid[] ids = [.. Enumerable.Range(0, CaseQuery.MaxSize + 10).Select(i => new Guid(i, 0, 0, new byte[8]))];

        Assert.That(Query(ids: [.. ids, .. ids]).Ids, Has.Count.EqualTo(CaseQuery.MaxSize));
    }

    [Test]
    public void Should_MeanNoOpinion_When_AFilterListIsEmpty()
    {
        Assert.That(Query(lifecycle: []).LifecycleStatus, Is.Empty);
    }

    [Test]
    public void Should_DeDuplicateAFilterList_When_ARepeatedValueIsGiven()
    {
        Assert.That(
            Query(lifecycle: [LifecycleStatus.APPROVED, LifecycleStatus.APPROVED]).LifecycleStatus,
            Is.EqualTo(new[] { LifecycleStatus.APPROVED }));
    }

    [TestCase(-3, 0)]
    [TestCase(0, 0)]
    [TestCase(4, 4)]
    public void Should_ClampThePageAtZero_When_ItIsNegative(int page, int expected)
    {
        Assert.That(Query(page: page).Page, Is.EqualTo(expected));
    }

    [TestCase(100000, 200)]
    [TestCase(0, 50)]
    [TestCase(-5, 50)]
    [TestCase(7, 7)]
    public void Should_ClampTheSize_When_ItIsOutOfRange(int size, int expected)
    {
        Assert.That(Query(size: size).Size, Is.EqualTo(expected));
    }

    [Test]
    public void Should_TrimTheReleaseVersion_When_ItIsGiven()
    {
        Assert.That(Query(releaseVersion: "  4.3.0 ").ReleaseVersion, Is.EqualTo("4.3.0"));
    }

    [Test]
    public void Should_BeUnfilteredWithDefaults_When_AWholeProjectTallyAsks()
    {
        var unfiltered = CaseQuery.Unfiltered();

        Assert.Multiple(() =>
        {
            Assert.That(unfiltered.Q, Is.Null);
            Assert.That(unfiltered.Tags, Is.Empty);
            Assert.That(unfiltered.Size, Is.EqualTo(CaseQuery.DefaultSize));
        });
    }
}

using Tcms.Http.Contract;
using Tcms.Repository.Cases;

namespace Tcms.Repository.UnitTests.Cases;

[TestFixture]
public sealed class CaseSuggestionAndSearchQueryTests
{
    private static CrossProjectSearchQuery Search(string? q = null, Guid? owner = null, IEnumerable<string>? tags = null,
        IEnumerable<LifecycleStatus>? lifecycle = null, IEnumerable<Guid>? projects = null, int size = 50) =>
        new(q, projects, owner, tags, lifecycle, null, null, 0, size, null);

    [TestCase(null, "%")]
    [TestCase("", "%")]
    [TestCase("   ", "%")]
    [TestCase("Click", "%click%")]
    [TestCase("100%", "%100\\%%")]
    [TestCase("a_b", "%a\\_b%")]
    [TestCase("a\\b", "%a\\\\b%")]
    public void Should_BuildTheLikePattern_When_AStepNeedleIsGiven(string? q, string expected)
    {
        Assert.That(StepSuggestionService.NeedleOf(q), Is.EqualTo(expected));
    }

    [Test]
    public void Should_BeUnbounded_When_OnlyAStatusIsGiven()
    {
        Assert.That(Search(lifecycle: [LifecycleStatus.APPROVED]).IsBounded, Is.False);
    }

    [Test]
    public void Should_BeUnbounded_When_OnlyAProjectIsGiven()
    {
        Assert.That(Search(projects: [Guid.Parse("0193f000-0000-7000-8000-00000000c001")]).IsBounded, Is.False);
    }

    [Test]
    public void Should_BeBounded_When_TextOwnerOrTagIsGiven()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Search("refund").IsBounded, Is.True);
            Assert.That(Search(owner: Guid.Parse("0193f000-0000-7000-8000-00000000b001")).IsBounded, Is.True);
            Assert.That(Search(tags: ["smoke"]).IsBounded, Is.True);
        });
    }

    [TestCase("r", true)]
    [TestCase("re", false)]
    [TestCase("TC-4", false)]
    [TestCase(null, false)]
    public void Should_RefuseASingleCharacter_When_ItIsNotACaseKey(string? q, bool tooShort)
    {
        Assert.That(Search(q).QueryTooShort, Is.EqualTo(tooShort));
    }

    [Test]
    public void Should_CarryTheOwnerAndTags_When_ConvertedToACaseQuery()
    {
        var owner = Guid.Parse("0193f000-0000-7000-8000-00000000b001");

        var query = Search("refund", owner, ["smoke"]).AsCaseQuery();

        Assert.Multiple(() =>
        {
            Assert.That(query.Q, Is.EqualTo("refund"));
            Assert.That(query.OwnerId, Is.EqualTo(owner));
            Assert.That(query.Tags, Is.EqualTo(new[] { "smoke" }));
            Assert.That(query.Unfiled, Is.False);
        });
    }

    [Test]
    public void Should_ClampTheSize_When_ItIsAboveTheMaximum()
    {
        Assert.That(Search("refund", size: 5000).Size, Is.EqualTo(CaseQuery.MaxSize));
    }

    [Test]
    public void Should_BindDefaultsAndLists_When_ListParametersAreAbsent()
    {
        var parameters = new CaseListParameters(
            Guid.Parse("0193f000-0000-7000-8000-00000000c001"), null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null);

        var query = parameters.ToQuery();

        Assert.Multiple(() =>
        {
            Assert.That(query.Page, Is.Zero);
            Assert.That(query.Size, Is.EqualTo(CaseQuery.DefaultSize));
            Assert.That(query.Unfiled, Is.False);
            Assert.That(query.Ids, Is.Empty);
        });
    }

    [Test]
    public void Should_BindDefaults_When_SearchParametersAreAbsent()
    {
        var query = new CaseSearchParameters(null, null, null, null, null, null, null, null, null, null).ToQuery();

        Assert.Multiple(() =>
        {
            Assert.That(query.Page, Is.Zero);
            Assert.That(query.Size, Is.EqualTo(CaseQuery.DefaultSize));
        });
    }
}

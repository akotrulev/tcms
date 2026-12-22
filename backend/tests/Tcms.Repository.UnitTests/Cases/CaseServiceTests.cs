using Tcms.Http.Contract;
using Tcms.Repository.Cases;

namespace Tcms.Repository.UnitTests.Cases;

[TestFixture]
public sealed class CaseServiceTests
{
    private static readonly Guid Payments = Guid.Parse("0193f000-0000-7000-8000-000000000001");
    private static readonly Guid Refunds = Guid.Parse("0193f000-0000-7000-8000-000000000002");
    private static readonly Guid Partial = Guid.Parse("0193f000-0000-7000-8000-000000000003");
    private static readonly Guid Smoke = Guid.Parse("0193f000-0000-7000-8000-000000000004");

    private static readonly IReadOnlyList<ClassificationDimension> Vocabulary =
    [
        Dimension(
            DimensionKeys.Area,
            new ClassificationValue(null, Payments, "Payments", null, "payments"),
            new ClassificationValue(null, Refunds, "Refunds", Payments, "payments.refunds"),
            new ClassificationValue(null, Partial, "Partial refund", Refunds, "payments.refunds.partial")),
        Dimension(DimensionKeys.TestType, new ClassificationValue(null, Smoke, "Smoke", null, "smoke")),
    ];

    private static ClassificationDimension Dimension(string key, params ClassificationValue[] values) =>
        new(ClassificationDimensionAppliesTo.BOTH, ClassificationDimensionCardinality.MULTI, true, Guid.Parse("0193f000-0000-7000-8000-0000000000d1"), key, false, key, values);

    [Test]
    public void Should_BeUnfiltered_When_NoValueIsNamed()
    {
        Assert.That(CaseService.SubtreeOf(null, DimensionKeys.Area, Vocabulary), Is.Null);
    }

    [Test]
    public void Should_IncludeEveryDescendant_When_AParentFeatureIsNamed()
    {
        Assert.That(CaseService.SubtreeOf(Payments, DimensionKeys.Area, Vocabulary), Is.EquivalentTo(new[] { Payments, Refunds, Partial }));
    }

    [Test]
    public void Should_IncludeOnlyTheLeaf_When_ALeafFeatureIsNamed()
    {
        Assert.That(CaseService.SubtreeOf(Partial, DimensionKeys.Area, Vocabulary), Is.EqualTo(new[] { Partial }));
    }

    [Test]
    public void Should_MatchNothing_When_TheValueBelongsToAnotherDimension()
    {
        Assert.That(CaseService.SubtreeOf(Smoke, DimensionKeys.Area, Vocabulary), Is.Empty);
    }

    [Test]
    public void Should_MatchNothing_When_TheValueNamesNothingLive()
    {
        Assert.That(CaseService.SubtreeOf(Guid.Parse("0193f000-0000-7000-8000-0000000000ff"), DimensionKeys.Area, Vocabulary), Is.Empty);
    }

    [Test]
    public void Should_ListTheFourGroupsInFilterBarOrder_When_FacetsAreBuilt()
    {
        var facets = CaseService.Facets(
            new Dictionary<string, int>(), new Dictionary<string, int>(), new Dictionary<string, int>(), new Dictionary<HealthSignal, int>());

        Assert.That(facets.Select(facet => facet.Key), Is.EqualTo(new[] { "lifecycleStatus", "automationStatus", "priority", "healthSignal" }));
    }

    [Test]
    public void Should_DropZeroCounts_When_FacetValuesAreBuilt()
    {
        var facets = CaseService.Facets(
            new Dictionary<string, int> { ["APPROVED"] = 3, ["DRAFT"] = 0 },
            new Dictionary<string, int>(),
            new Dictionary<string, int>(),
            new Dictionary<HealthSignal, int> { [HealthSignal.UNLINKED] = 2, [HealthSignal.ORPHANED] = 0 });

        Assert.Multiple(() =>
        {
            Assert.That(facets[0].Values.Select(value => (value.Id, value.Count)), Is.EqualTo(new[] { ("APPROVED", 3) }));
            Assert.That(facets[3].Values.Select(value => (value.Id, value.Count)), Is.EqualTo(new[] { ("UNLINKED", 2) }));
        });
    }

    [Test]
    public void Should_ListHealthInTheJavaOrder_When_SeveralSignalsAreCounted()
    {
        var facets = CaseService.Facets(
            new Dictionary<string, int>(),
            new Dictionary<string, int>(),
            new Dictionary<string, int>(),
            new Dictionary<HealthSignal, int> { [HealthSignal.INCOMPLETE] = 1, [HealthSignal.STALE_APPROVAL] = 1 });

        Assert.That(facets[3].Values.Select(value => value.Id), Is.EqualTo(new[] { "STALE_APPROVAL", "INCOMPLETE" }));
    }
}

using Tcms.Http.Contract;
using Tcms.Repository.Cases;
using static Tcms.Repository.UnitTests.Cases.CaseEditFixtures;

namespace Tcms.Repository.UnitTests.Cases;

/// <summary>A test case takes values of the lists that apply to cases, and none of an issue-only list (plan 040).</summary>
[TestFixture]
public sealed class CaseAppliesToTests
{
    private static readonly Guid CaseOnly = Guid.Parse("0193f000-0000-7000-8000-0000000a1001");
    private static readonly Guid Shared = Guid.Parse("0193f000-0000-7000-8000-0000000a1002");
    private static readonly Guid IssueOnly = Guid.Parse("0193f000-0000-7000-8000-0000000a1003");

    private static ClassificationDimension List(ClassificationDimensionAppliesTo appliesTo, Guid value) =>
        new(
            appliesTo, ClassificationDimensionCardinality.SINGLE, false, value, "list", false, "List",
            [new ClassificationValue(null, value, "value", null, "value")]);

    private static ClassificationVocabulary Vocabulary() =>
        ClassificationVocabulary.Of(
        [
            List(ClassificationDimensionAppliesTo.CASE, CaseOnly),
            List(ClassificationDimensionAppliesTo.BOTH, Shared),
            List(ClassificationDimensionAppliesTo.ISSUE, IssueOnly),
        ]);

    [Test]
    public void Should_OfferOnlyTheValuesOfListsThatApplyToCases_When_TheVocabularyIsRead() =>
        Assert.That(Vocabulary().LiveValueIds, Is.EquivalentTo(new[] { CaseOnly, Shared }));

    [Test]
    public void Should_RefuseTheWrite_When_ItNamesAValueOfAnIssueOnlyList() =>
        Assert.That(
            ErrorsOf(
                Request() with { ClassificationValueIds = [IssueOnly] },
                Context() with { Vocabulary = Vocabulary() }).Keys,
            Is.EqualTo(new[] { "classificationValueIds" }));
}

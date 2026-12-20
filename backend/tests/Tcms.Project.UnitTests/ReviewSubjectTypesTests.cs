using Tcms.Project.Persistence;
using Contract = Tcms.Http.Contract;

namespace Tcms.Project.UnitTests;

/// <summary>What each review subject type stands for: its column, its noun, the key its writes cost and whether a project reviews it.</summary>
[TestFixture]
public sealed class ReviewSubjectTypesTests
{
    [TestCase(ReviewSubjectType.Case, "CASE", "case")]
    [TestCase(ReviewSubjectType.Suite, "SUITE", "suite")]
    [TestCase(ReviewSubjectType.Plan, "PLAN", "plan")]
    [TestCase(ReviewSubjectType.Doc, "DOC", "doc")]
    public void Should_SpellTheJavaEnum_When_ASubjectTypeIsStoredGatedOrNamed(
        ReviewSubjectType subjectType, string column, string noun) =>
        Assert.Multiple(() =>
        {
            Assert.That(ReviewSubjectTypes.ColumnOf(subjectType), Is.EqualTo(column));
            Assert.That(ReviewSubjectTypes.NounOf(subjectType), Is.EqualTo(noun));
            Assert.That(ReviewSubjectTypes.FromColumn(column), Is.EqualTo(subjectType));
            Assert.That(ReviewSubjectTypes.ToContract(subjectType).ToString(), Is.EqualTo(column));
        });

    [TestCase("CASE", ReviewSubjectType.Case)]
    [TestCase(" plan ", ReviewSubjectType.Plan)]
    [TestCase("Doc", ReviewSubjectType.Doc)]
    public void Should_ParseWithoutCase_When_ARequestNamesASubjectType(string sent, ReviewSubjectType expected) =>
        Assert.Multiple(() =>
        {
            Assert.That(ReviewSubjectTypes.TryParse(sent, out var parsed), Is.True);
            Assert.That(parsed, Is.EqualTo(expected));
        });

    [TestCase("RUN")]
    [TestCase("")]
    [TestCase(null)]
    public void Should_Refuse_When_TheRequestNamesNoSubjectType(string? sent) =>
        Assert.That(ReviewSubjectTypes.TryParse(sent, out _), Is.False);

    [Test]
    public void Should_FailLoudly_When_TheColumnHoldsAnUnknownValue() =>
        Assert.Throws<InvalidOperationException>(() => ReviewSubjectTypes.FromColumn("case"));

    [Test]
    public void Should_ChargeContributeForEveryWrite_When_AnySubjectIsReviewed() =>
        Assert.That(ReviewSubjectTypes.WritePermission, Is.EqualTo("project:contribute"));

    [Test]
    public void Should_EqualTheContractsName_When_EveryMemberIsConverted() =>
        Assert.That(
            Enum.GetValues<ReviewSubjectType>().Select(ReviewSubjectTypes.ToContract),
            Is.EqualTo(new[] { Contract.ReviewSubjectType.CASE, Contract.ReviewSubjectType.SUITE, Contract.ReviewSubjectType.PLAN, Contract.ReviewSubjectType.DOC }));

    [TestCase(ReviewSubjectType.Case)]
    [TestCase(ReviewSubjectType.Suite)]
    [TestCase(ReviewSubjectType.Plan)]
    [TestCase(ReviewSubjectType.Doc)]
    public void Should_ReadOnlyItsOwnSwitch_When_AskedWhetherASubjectTypeIsReviewed(ReviewSubjectType subjectType)
    {
        var only = ProjectSettings.Defaults with
        {
            ReviewEnabledCase = subjectType == ReviewSubjectType.Case,
            ReviewEnabledSuite = subjectType == ReviewSubjectType.Suite,
            ReviewEnabledPlan = subjectType == ReviewSubjectType.Plan,
            ReviewEnabledDoc = subjectType == ReviewSubjectType.Doc,
        };

        Assert.That(
            Enum.GetValues<ReviewSubjectType>().Where(only.ReviewEnabledFor),
            Is.EqualTo(new[] { subjectType }));
    }

    [Test]
    public void Should_Throw_When_AnUndefinedSubjectTypeIsAsked() =>
        Assert.Multiple(() =>
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => ReviewSubjectTypes.ColumnOf((ReviewSubjectType)99));
            Assert.Throws<ArgumentOutOfRangeException>(() => ProjectSettings.Defaults.ReviewEnabledFor((ReviewSubjectType)99));
        });
}

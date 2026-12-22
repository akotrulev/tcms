using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Project.UnitTests.Classification;

/// <summary>The stored <c>applies_to</c> values the vocabulary answers with, as <c>V25</c>'s check allows them (plan 040).</summary>
[TestFixture]
public sealed class AppliesToTests
{
    [TestCase("CASE", ClassificationDimensionAppliesTo.CASE)]
    [TestCase("ISSUE", ClassificationDimensionAppliesTo.ISSUE)]
    [TestCase("BOTH", ClassificationDimensionAppliesTo.BOTH)]
    public void Should_AnswerAppliesTo_When_TheColumnHoldsAnAllowedValue(string stored, ClassificationDimensionAppliesTo expected) =>
        Assert.That(ContractEnum.Parse<ClassificationDimensionAppliesTo>(stored), Is.EqualTo(expected));
}

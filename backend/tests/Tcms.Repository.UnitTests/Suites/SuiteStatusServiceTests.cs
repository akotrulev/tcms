using Tcms.Http.Contract;
using Tcms.Repository.Suites;

namespace Tcms.Repository.UnitTests.Suites;

/// <summary>The two pure rules of the status service: reading the status a caller spelled, and the audit verb for the edge it moved along.</summary>
[TestFixture]
public sealed class SuiteStatusServiceTests
{
    [TestCase("DRAFT", LifecycleStatus.DRAFT)]
    [TestCase("in_review", LifecycleStatus.IN_REVIEW)]
    [TestCase("  Approved ", LifecycleStatus.APPROVED)]
    [TestCase("DEPRECATED", LifecycleStatus.DEPRECATED)]
    public void Should_ReadAStatusAnyCaseTrimmed_When_ItIsSpelledByTheCaller(string value, LifecycleStatus expected) =>
        Assert.That(SuiteStatusService.Parse(value), Is.EqualTo(expected));

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    [TestCase("ARCHIVED")]
    [TestCase("1")]
    public void Should_ReadNothing_When_TheValueIsNotAStatus(string? value) =>
        Assert.That(SuiteStatusService.Parse(value), Is.Null);

    [TestCase(LifecycleStatus.DRAFT, LifecycleStatus.IN_REVIEW, "suite.submitted")]
    [TestCase(LifecycleStatus.IN_REVIEW, LifecycleStatus.APPROVED, "suite.approved")]
    [TestCase(LifecycleStatus.DRAFT, LifecycleStatus.DEPRECATED, "suite.deprecated")]
    [TestCase(LifecycleStatus.APPROVED, LifecycleStatus.DRAFT, "suite.unapproved")]
    [TestCase(LifecycleStatus.DEPRECATED, LifecycleStatus.DRAFT, "suite.revived")]
    [TestCase(LifecycleStatus.IN_REVIEW, LifecycleStatus.DRAFT, "suite.withdrawn")]
    public void Should_NameTheActByWhereItCameFrom_When_ASuiteMoves(LifecycleStatus previous, LifecycleStatus target, string expected) =>
        Assert.That(SuiteStatusService.ActionFor(previous, target), Is.EqualTo(expected));
}

namespace Tcms.Identity.UnitTests;

/// <summary>
/// The strongest-wins merge, the pair it refuses, the token ceiling's narrowing and the stored values. Ported from
/// <c>backend/src/test/java/com/tcms/identity/PermissionQualifierTest.java</c>; the <see cref="PermissionQualifiers.NarrowedBy"/>
/// cases are new (the Java proved it only through the token tests).
/// </summary>
[TestFixture]
public sealed class PermissionQualifierTests
{
    private static readonly PermissionQualifier[] Every = Enum.GetValues<PermissionQualifier>();

    [TestCaseSource(nameof(Every))]
    public void Should_Absorb_When_AllMeetsAnything(PermissionQualifier other)
    {
        Assert.Multiple(() =>
        {
            Assert.That(PermissionQualifier.All.Strongest(other), Is.EqualTo(PermissionQualifier.All));
            Assert.That(other.Strongest(PermissionQualifier.All), Is.EqualTo(PermissionQualifier.All));
        });
    }

    [TestCaseSource(nameof(Every))]
    public void Should_ChangeNothing_When_NoneMeetsAnything(PermissionQualifier other)
    {
        Assert.Multiple(() =>
        {
            Assert.That(PermissionQualifier.None.Strongest(other), Is.EqualTo(other));
            Assert.That(other.Strongest(PermissionQualifier.None), Is.EqualTo(other));
        });
    }

    [TestCaseSource(nameof(Every))]
    public void Should_BeItself_When_MergedWithItself(PermissionQualifier value)
    {
        Assert.That(value.Strongest(value), Is.EqualTo(value));
    }

    [TestCase(PermissionQualifier.Own, PermissionQualifier.PlanScope)]
    [TestCase(PermissionQualifier.PlanScope, PermissionQualifier.Own)]
    public void Should_RefuseToMerge_When_TwoDifferentRestrictionsMeet(PermissionQualifier left, PermissionQualifier right)
    {
        Assert.That(() => left.Strongest(right),
            Throws.InvalidOperationException.With.Message.Contains("restrict different things"));
    }

    [TestCase(PermissionQualifier.All, PermissionQualifier.All, PermissionQualifier.All)]
    [TestCase(PermissionQualifier.All, PermissionQualifier.Own, PermissionQualifier.Own)]
    [TestCase(PermissionQualifier.PlanScope, PermissionQualifier.All, PermissionQualifier.PlanScope)]
    [TestCase(PermissionQualifier.None, PermissionQualifier.All, PermissionQualifier.None)]
    [TestCase(PermissionQualifier.All, PermissionQualifier.None, PermissionQualifier.None)]
    [TestCase(PermissionQualifier.Own, PermissionQualifier.PlanScope, PermissionQualifier.None)]
    public void Should_IntersectWithTheCeiling_When_Narrowed(
        PermissionQualifier held, PermissionQualifier ceiling, PermissionQualifier expected)
    {
        Assert.That(held.NarrowedBy(ceiling), Is.EqualTo(expected));
    }

    [TestCase("ALL", PermissionQualifier.All)]
    [TestCase("OWN", PermissionQualifier.Own)]
    [TestCase("PLAN_SCOPE", PermissionQualifier.PlanScope)]
    public void Should_ReadTheValue_When_TheCheckConstraintPermitsIt(string stored, PermissionQualifier expected)
    {
        Assert.That(PermissionQualifiers.OfStored(stored), Is.EqualTo(expected));
    }

    [TestCase("NONE")]
    [TestCase("PROJECT_SCOPE")]
    public void Should_Throw_When_TheStoredValueIsNoQualifierAnyCodeImplements(string stored)
    {
        Assert.That(() => PermissionQualifiers.OfStored(stored), Throws.InvalidOperationException.With.Message.Contains(stored));
    }
}

using System.Reflection;
using Tcms.Http.Contract;
using Tcms.Repository.Cases;
using Tcms.Repository.Persistence;

namespace Tcms.Repository.UnitTests.Cases;

/// <summary>
/// The Java <c>CaseHealthAttributesTest</c>: every <see cref="HealthSignal"/> names a real boolean column on
/// <see cref="CaseHealth"/>. In Java the name was a string and a typo threw only on the one filter that used it; here it is an
/// expression, so what is left to check is that each signal has a row and no two share a column.
/// </summary>
[TestFixture]
public sealed class HealthSignalsTests
{
    [Test]
    public void Should_NameABooleanPropertyOfCaseHealth_When_ASignalIsListed()
    {
        var types = HealthSignals.All
            .Select(entry => typeof(CaseHealth).GetProperty(entry.Attribute, BindingFlags.Public | BindingFlags.Instance)?.PropertyType)
            .ToList();

        Assert.That(types, Has.All.EqualTo(typeof(bool)));
    }

    [Test]
    public void Should_ShareNoColumn_When_TwoSignalsAreListed()
    {
        Assert.That(HealthSignals.All.Select(entry => entry.Attribute), Is.Unique);
    }

    [Test]
    public void Should_ListEveryContractSignalOnce_When_TheTableIsRead()
    {
        Assert.That(HealthSignals.All.Select(entry => entry.Signal), Is.EquivalentTo(Enum.GetValues<HealthSignal>()));
    }

    [Test]
    public void Should_FollowTheJavaOrder_When_TheTableIsRead()
    {
        Assert.That(
            HealthSignals.All.Select(entry => entry.Signal).Take(3),
            Is.EqualTo(new[] { HealthSignal.OUTDATED_SPEC_CHANGED, HealthSignal.STALE_APPROVAL, HealthSignal.CONDITION_DRIFT }));
    }

    [TestCase(HealthSignal.OUTDATED_SPEC_CHANGED, HealthSignalSeverity.ERROR)]
    [TestCase(HealthSignal.STALE_APPROVAL, HealthSignalSeverity.WARNING)]
    [TestCase(HealthSignal.UNLINKED, HealthSignalSeverity.INFO)]
    public void Should_CarryTheJavaSeverity_When_ASignalIsLookedUp(HealthSignal signal, HealthSignalSeverity severity)
    {
        Assert.That(HealthSignals.Of(signal).Severity, Is.EqualTo(severity));
    }

    [Test]
    public void Should_ReadEveryNamedColumn_When_ASignalListIsCombined()
    {
        var predicate = HealthSignals.AnyOf([HealthSignal.UNLINKED, HealthSignal.ORPHANED]).ToString();

        Assert.Multiple(() =>
        {
            Assert.That(predicate, Does.Contain("health.Unlinked"));
            Assert.That(predicate, Does.Contain("health.Orphaned"));
            Assert.That(predicate, Does.Contain("OrElse"));
        });
    }

    [Test]
    public void Should_ListMostSevereFirstAndKeepJavaOrderWithinASeverity_When_SignalsAreRanked()
    {
        var ranked = HealthSignals.Rank(
            [HealthSignals.Of(HealthSignal.UNLINKED), HealthSignals.Of(HealthSignal.NEVER_EXECUTED), HealthSignals.Of(HealthSignal.STALE_APPROVAL),
             HealthSignals.Of(HealthSignal.STALE_AUTOMATION)]);

        Assert.That(
            ranked.Select(raised => raised.Signal),
            Is.EqualTo(new[] { HealthSignal.STALE_AUTOMATION, HealthSignal.NEVER_EXECUTED, HealthSignal.STALE_APPROVAL, HealthSignal.UNLINKED }));
    }

    [Test]
    public void Should_CarryEachSignalsSeverity_When_SignalsAreRanked()
    {
        var ranked = HealthSignals.Rank([HealthSignals.Of(HealthSignal.ORPHANED)]);

        Assert.That(ranked, Is.EqualTo(new[] { new RaisedSignal(HealthSignalSeverity.INFO, HealthSignal.ORPHANED) }));
    }

    [Test]
    public void Should_ListNothing_When_NoSignalIsRaised()
    {
        Assert.That(HealthSignals.Rank([]), Is.Empty);
    }
}

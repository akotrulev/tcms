using System.Reflection;
using System.Runtime.CompilerServices;
using Tcms.Http.Contract;
using Tcms.Repository.Cases;
using Tcms.Repository.Persistence;

namespace Tcms.Repository.UnitTests.Cases;

/// <summary>
/// The Java <c>RaisedSignalTest</c>: <see cref="CaseHealth.Signals"/> — the severity beside each signal, and the order. The severity table is written out here
/// rather than read off <see cref="HealthSignals"/>, so a change to any member is typed twice: once as a product decision and once here. The row is built by
/// reflection over the very column names <see cref="HealthSignals"/> publishes, so a signal whose column stopped resolving fails here too instead of raising nothing.
/// </summary>
[TestFixture]
public sealed class RaisedSignalTests
{
    private static readonly IReadOnlyDictionary<HealthSignal, HealthSignalSeverity> Decided = new Dictionary<HealthSignal, HealthSignalSeverity>
    {
        [HealthSignal.OUTDATED_SPEC_CHANGED] = HealthSignalSeverity.ERROR,
        [HealthSignal.CONDITION_DRIFT] = HealthSignalSeverity.ERROR,
        [HealthSignal.STALE_AUTOMATION] = HealthSignalSeverity.ERROR,
        [HealthSignal.STALE_APPROVAL] = HealthSignalSeverity.WARNING,
        [HealthSignal.NEVER_EXECUTED] = HealthSignalSeverity.WARNING,
        [HealthSignal.LONG_UNEXECUTED] = HealthSignalSeverity.WARNING,
        [HealthSignal.FAILING_REPEATEDLY] = HealthSignalSeverity.WARNING,
        [HealthSignal.UNDECLARED_AUTOMATION] = HealthSignalSeverity.WARNING,
        [HealthSignal.UNLINKED] = HealthSignalSeverity.INFO,
        [HealthSignal.ORPHANED] = HealthSignalSeverity.INFO,
        [HealthSignal.INCOMPLETE] = HealthSignalSeverity.INFO,
    };

    [Test]
    public void Should_CarryTheDecidedSeverity_When_ASignalIsLookedUp()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Decided.Keys, Is.EquivalentTo(Enum.GetValues<HealthSignal>()), "a signal with no entry here is a severity nobody decided");
            Assert.That(
                Enum.GetValues<HealthSignal>().Select(signal => (signal, HealthSignals.Of(signal).Severity)),
                Is.EquivalentTo(Decided.Select(entry => (entry.Key, entry.Value))),
                "each signal reads as its decided severity on every chip, tile and facet");
        });
    }

    [Test]
    public void Should_KeepTheAutomationPairAsymmetric_When_SeveritiesAreRead()
    {
        // Stale automation is a result the team believes it is getting and is not, so a red test can stay invisible for as long as it lasts; undeclared
        // automation is a result arriving that no coverage number counts, which understates a percentage and costs nobody a missed defect.
        Assert.Multiple(() =>
        {
            Assert.That(HealthSignals.Of(HealthSignal.STALE_AUTOMATION).Severity, Is.EqualTo(HealthSignalSeverity.ERROR));
            Assert.That(HealthSignals.Of(HealthSignal.UNDECLARED_AUTOMATION).Severity, Is.EqualTo(HealthSignalSeverity.WARNING));
        });
    }

    [Test]
    public void Should_DeclareSeverityWorstFirst_When_TheSortRelies()
    {
        // Ordering by an enum is ordering by its number: alphabetising these four silently inverts the grid's chip and the dashboard's panel.
        Assert.That(
            Enum.GetValues<HealthSignalSeverity>(),
            Is.EqualTo(new[] { HealthSignalSeverity.ERROR, HealthSignalSeverity.WARNING, HealthSignalSeverity.INFO, HealthSignalSeverity.NEUTRAL }));
    }

    [Test]
    public void Should_NotRenderABrokenCaseBelowAMissingLink_When_BothAreRaised()
    {
        // CaseGrid renders the first signal as the row's chip and the rest as "+n"; in declaration order UNLINKED is first and hid a stopped automation.
        Assert.That(
            SignalsOf(HealthSignal.UNLINKED, HealthSignal.STALE_AUTOMATION),
            Is.EqualTo(new[] { HealthSignal.STALE_AUTOMATION, HealthSignal.UNLINKED }));
    }

    [Test]
    public void Should_SortAllThreeSeveritiesWorstFirst_When_EachIsRaised()
    {
        Assert.That(
            SignalsOf(HealthSignal.UNLINKED, HealthSignal.NEVER_EXECUTED, HealthSignal.CONDITION_DRIFT),
            Is.EqualTo(new[] { HealthSignal.CONDITION_DRIFT, HealthSignal.NEVER_EXECUTED, HealthSignal.UNLINKED }));
    }

    [Test]
    public void Should_KeepDeclarationOrder_When_SeveritiesTie()
    {
        // A stable sort is load-bearing: an unstable one makes the row's one visible chip vary between two requests over the same unchanged case.
        Assert.Multiple(() =>
        {
            Assert.That(
                SignalsOf(HealthSignal.STALE_AUTOMATION, HealthSignal.OUTDATED_SPEC_CHANGED),
                Is.EqualTo(new[] { HealthSignal.OUTDATED_SPEC_CHANGED, HealthSignal.STALE_AUTOMATION }));
            Assert.That(
                SignalsOf(HealthSignal.FAILING_REPEATEDLY, HealthSignal.STALE_APPROVAL),
                Is.EqualTo(new[] { HealthSignal.STALE_APPROVAL, HealthSignal.FAILING_REPEATEDLY }));
        });
    }

    [Test]
    public void Should_CarryEachEntryItsOwnSeverity_When_EverySignalIsRaised()
    {
        // The failure this pairing makes impossible is an off-by-one: two lists assembled separately and zipped, so every chip renders the previous signal's colour.
        var raised = Raise([.. Enum.GetValues<HealthSignal>()]).Signals();

        Assert.Multiple(() =>
        {
            Assert.That(raised, Has.Count.EqualTo(Enum.GetValues<HealthSignal>().Length));
            Assert.That(raised, Has.All.Matches<RaisedSignal>(entry => entry.Severity == Decided[entry.Signal]));
        });
    }

    [Test]
    public void Should_HaveNoEntries_When_NothingIsRaised()
    {
        Assert.That(Raise().Signals(), Is.Empty);
    }

    private static List<HealthSignal> SignalsOf(params HealthSignal[] raised) => [.. Raise(raised).Signals().Select(entry => entry.Signal)];

    /// <summary>A <see cref="CaseHealth"/> raising exactly <paramref name="raised"/>, written through the column names <see cref="HealthSignals"/> publishes.</summary>
    private static CaseHealth Raise(params HealthSignal[] raised)
    {
        var row = (CaseHealth)RuntimeHelpers.GetUninitializedObject(typeof(CaseHealth));
        foreach (var signal in raised)
        {
            var property = typeof(CaseHealth).GetProperty(HealthSignals.Of(signal).Attribute, BindingFlags.Public | BindingFlags.Instance);
            Assert.That(property, Is.Not.Null, $"{signal} names no column on CaseHealth, so this fixture would raise nothing and every assertion would pass vacuously");
            property!.SetValue(row, true);
        }

        return row;
    }
}

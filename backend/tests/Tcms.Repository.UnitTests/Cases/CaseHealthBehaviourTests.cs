using Tcms.Http.Contract;
using Tcms.Repository.Cases;
using Tcms.Repository.Persistence;

namespace Tcms.Repository.UnitTests.Cases;

/// <summary>What a <c>case_health</c> row says about a case's last result, and the tally of signals over a page of them.</summary>
[TestFixture]
public sealed class CaseHealthBehaviourTests
{
    private static readonly Guid CaseId = Guid.Parse("0193f000-0000-7000-8000-00000000d001");
    private static readonly DateTime Moment = new(2026, 12, 1, 9, 30, 0, DateTimeKind.Unspecified);

    [Test]
    public void Should_BeNeverRun_When_ThereIsNoExecutionMoment()
    {
        Assert.That(CaseHealth.ResultOf(CaseId, null, "PASSED", "4.3.0", "chrome"), Is.Null);
    }

    [Test]
    public void Should_ReadTheMomentAsUtc_When_AResultIsRendered()
    {
        var result = CaseHealth.ResultOf(CaseId, Moment, "FAILED", "4.3.0", "chrome");

        Assert.Multiple(() =>
        {
            Assert.That(result?.ExecutedAt, Is.EqualTo(new DateTimeOffset(2026, 12, 1, 9, 30, 0, TimeSpan.Zero)));
            Assert.That(result?.StatusKind, Is.EqualTo(StatusKind.FAILED));
            Assert.That(result?.ReleaseVersion, Is.EqualTo("4.3.0"));
            Assert.That(result?.ConfigurationName, Is.EqualTo("chrome"));
        });
    }

    [Test]
    public void Should_AnswerAnEmptyConfigurationName_When_TheRowPredatesTheColumn()
    {
        Assert.That(CaseHealth.ResultOf(CaseId, Moment, "PASSED", null, null)?.ConfigurationName, Is.Empty);
    }

    [Test]
    public void Should_Refuse_When_AMomentHasNoStatusKind()
    {
        Assert.Throws<InvalidOperationException>(() => CaseHealth.ResultOf(CaseId, Moment, null, null, null));
    }

    [Test]
    public void Should_CountEverySignalAtZero_When_NoHealthRowMatched()
    {
        var counts = CaseSearch.HealthTotals.None.BySignal();

        Assert.Multiple(() =>
        {
            Assert.That(counts.Keys, Is.EquivalentTo(Enum.GetValues<HealthSignal>()));
            Assert.That(counts.Values, Has.All.Zero);
        });
    }

    [Test]
    public void Should_KeyEachCountByItsOwnSignal_When_TotalsAreMapped()
    {
        var totals = new CaseSearch.HealthTotals(1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11);

        var counts = totals.BySignal();

        Assert.Multiple(() =>
        {
            Assert.That(counts[HealthSignal.OUTDATED_SPEC_CHANGED], Is.EqualTo(1));
            Assert.That(counts[HealthSignal.FAILING_REPEATEDLY], Is.EqualTo(8));
            Assert.That(counts[HealthSignal.UNDECLARED_AUTOMATION], Is.EqualTo(10));
            Assert.That(counts[HealthSignal.INCOMPLETE], Is.EqualTo(11));
        });
    }
}

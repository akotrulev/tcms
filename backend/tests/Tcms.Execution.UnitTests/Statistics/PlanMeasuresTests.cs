using Tcms.Execution.Plans;
using Tcms.Execution.Statistics;
using Tcms.Execution.UnitTests.Runs;

namespace Tcms.Execution.UnitTests.Statistics;

[TestFixture]
public sealed class PlanMeasuresTests
{
    private static readonly string Exit =
        """[{"metric":"pass_rate","op":">=","value":50},{"metric":"coverage","op":">=","value":90},{"metric":"open_critical","op":"=","value":0}]""";

    private static HashSet<Guid> Scope(params int[] cases) => [.. cases.Select(TestIds.Of)];

    private static Dictionary<Guid, LatestResult> Results(params (int Case, string Kind, bool Covered)[] results) =>
        results.ToDictionary(
            result => TestIds.Of(result.Case),
            result => new LatestResult(TestIds.Of(100), TestIds.Of(result.Case), result.Kind, result.Covered));

    private static PlanMeasures Measure(HashSet<Guid> scope, Dictionary<Guid, LatestResult> results) =>
        PlanMeasures.Of(PlanCriteria.Parse(Exit), scope, results);

    [Test]
    public void Should_ClaimNothing_When_TheScopeIsEmpty() =>
        Assert.That(Measure(Scope(), Results((1, "PASSED", true))), Is.EqualTo(new PlanMeasures(null, null, 0, 3)));

    [Test]
    public void Should_HaveNoPassRate_When_OnlyCasesOutsideTheScopeHaveResults() =>
        Assert.That(Measure(Scope(1, 2), Results((9, "PASSED", true))), Is.EqualTo(new PlanMeasures(null, 0d, 0, 3)));

    [Test]
    public void Should_ReportAZeroPassRate_When_EveryResultFailed() =>
        Assert.That(Measure(Scope(1), Results((1, "FAILED", true))).PassRate, Is.Zero);

    [Test]
    public void Should_MeasureOverTheScopeAndCountTheMetCriteria_When_ResultsExist() =>
        Assert.That(
            Measure(Scope(1, 2), Results((1, "PASSED", true), (2, "RETEST", true))),
            Is.EqualTo(new PlanMeasures(50d, 100d, 2, 3)));

    [TestCase(">=", 50, true)]
    [TestCase(">", 50, false)]
    [TestCase("<=", 50, true)]
    [TestCase("<", 50, false)]
    [TestCase("=", 50, true)]
    [TestCase("==", 49, false)]
    [TestCase("!=", 49, true)]
    [TestCase("<>", 50, false)]
    [TestCase("=>", 50, null)]
    public void Should_ScoreTheOperator_When_AnActualExists(string op, double target, bool? met)
    {
        var criteria = PlanCriteria.Parse($$"""[{"metric":"coverage","op":"{{op}}","value":{{target}}}]""");

        var evaluated = PlanCriteria.Evaluate(criteria, new Dictionary<string, double> { ["coverage"] = 50 });

        Assert.That(evaluated.Single().Met, Is.EqualTo(met));
    }

    [Test]
    public void Should_CompareTheUnroundedValue_When_ItRoundsUpToTheTarget()
    {
        var criteria = PlanCriteria.Parse("""[{"metric":"coverage","op":">=","value":95}]""");

        var evaluated = PlanCriteria.Evaluate(criteria, new Dictionary<string, double> { ["coverage"] = 94.96 });

        Assert.Multiple(() =>
        {
            Assert.That(evaluated.Single().Actual, Is.EqualTo(95.0), "shown");
            Assert.That(evaluated.Single().Met, Is.False, "judged");
        });
    }

    [Test]
    public void Should_LeaveTheCriterionUnevaluated_When_ItsMetricHasNoActual()
    {
        var criteria = PlanCriteria.Parse("""[{"metric":"open_critical","op":"=","value":0}]""");

        var evaluated = PlanCriteria.Evaluate(criteria, new Dictionary<string, double> { ["coverage"] = 50 });

        Assert.That(evaluated, Is.EqualTo(criteria));
    }
}

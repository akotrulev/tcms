using NSubstitute;

namespace Tcms.Reporting.UnitTests;

/// <summary>The registry of report types and the one refusal for a type the server cannot produce.</summary>
[TestFixture]
public sealed class ReportComputationsTests
{
    private static IReportComputation Computing(string type)
    {
        var computation = Substitute.For<IReportComputation>();
        computation.Type.Returns(type);
        return computation;
    }

    private static ReportComputations Registry() => new([Computing("run_summary"), Computing("aggregate_execution")]);

    [Test]
    public void Should_ListTheTypesSorted_When_Asked() =>
        Assert.That(Registry().Supported, Is.EqualTo(new[] { "aggregate_execution", "run_summary" }));

    [Test]
    public void Should_Refuse_When_TwoComputationsClaimOneType() =>
        Assert.That(
            () => new ReportComputations([Computing("run_summary"), Computing("run_summary")]),
            Throws.InvalidOperationException.With.Message.StartsWith("Two report computations claim 'run_summary': "));

    [Test]
    public void Should_FindTheComputation_When_TheTypeIsKnown()
    {
        var registry = Registry();

        Assert.Multiple(() =>
        {
            Assert.That(registry.Find("run_summary")?.Type, Is.EqualTo("run_summary"));
            Assert.That(registry.Require("run_summary").Type, Is.EqualTo("run_summary"));
            Assert.That(registry.Find(null), Is.Null);
            Assert.That(registry.Find("RUN_SUMMARY"), Is.Null);
        });
    }

    [Test]
    public void Should_Throw_When_AnAcceptedJobNamesNoComputation() =>
        Assert.That(
            () => Registry().Require("burn_down"),
            Throws.InvalidOperationException.With.Message.EqualTo(
                "No computation for report type 'burn_down', yet a job was accepted for it"));

    [TestCase(null, "Say which report this is. This server can produce: aggregate_execution, run_summary.")]
    [TestCase(" ", "Say which report this is. This server can produce: aggregate_execution, run_summary.")]
    [TestCase("burn_down", "This server has no report called 'burn_down'. It can produce: aggregate_execution, run_summary.")]
    public void Should_NameWhatItCanProduce_When_TheTypeCannotBeUsed(string? type, string sentence) =>
        Assert.That(new ReportTypes(Registry()).Refusal(type), Is.EqualTo(sentence));

    [Test]
    public void Should_NotRefuse_When_TheTypeIsKnown() =>
        Assert.That(new ReportTypes(Registry()).Refusal("run_summary"), Is.Null);
}

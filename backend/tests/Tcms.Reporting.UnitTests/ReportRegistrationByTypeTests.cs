using Microsoft.Extensions.DependencyInjection;

namespace Tcms.Reporting.UnitTests;

/// <summary>Every report is one scoped instance, under its own interface and in the registry of types.</summary>
[TestFixture]
public sealed class ReportRegistrationByTypeTests
{
    [Test]
    public async Task Should_ListTheThreeTypes_When_TheModuleIsRegistered()
    {
        await using var provider = ReportingServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var computations = scope.ServiceProvider.GetRequiredService<ReportComputations>();

        Assert.That(computations.Supported, Is.EqualTo(new[] { "aggregate_execution", "coverage_matrix", "run_summary" }));
    }

    [TestCase(typeof(IRunSummaryReport), "run_summary", "A single run: ")]
    [TestCase(typeof(ICoverageMatrixReport), "coverage_matrix", "A specification with its verification evidence inline: ")]
    public async Task Should_BeOneLiveReportUnderBothInterfaces_When_Registered(Type face, string type, string description)
    {
        await using var provider = ReportingServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var report = (IReportComputation)scope.ServiceProvider.GetRequiredService(face);

        Assert.Multiple(() =>
        {
            Assert.That(scope.ServiceProvider.GetRequiredService<ReportComputations>().Require(type), Is.SameAs(report));
            Assert.That(report.Freshness, Is.EqualTo(DataFreshness.Live));
            Assert.That(report.Description, Does.StartWith(description));
        });
    }
}

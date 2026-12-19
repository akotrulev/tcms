using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy;

namespace Tcms.Reporting.UnitTests;

/// <summary>The run summary and coverage matrix run under plan 031 §4's span, which names which of them it was.</summary>
[TestFixture]
public sealed class ReportComputeSpanTests
{
    private static readonly Guid Company = new("00000000-0000-7000-8000-000000000001");
    private static readonly Guid Project = new("00000000-0000-7000-8000-000000000002");

    [TestCase(typeof(IRunSummaryReport), "run_summary")]
    [TestCase(typeof(ICoverageMatrixReport), "coverage_matrix")]
    public async Task Should_NameTheReportOnTheFailedSpan_When_ARequiredParameterIsMissing(Type face, string type)
    {
        var stopped = new List<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == "Tcms.Reporting",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = stopped.Add,
        };
        ActivitySource.AddActivityListener(listener);
        await using var provider = ReportingServices.Build();
        await using var scope = provider.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterCompany(Company);
        var report = (IReportComputation)scope.ServiceProvider.GetRequiredService(face);

        Assert.CatchAsync<ArgumentException>(
            () => report.ComputeAsync(Project, ReportParameters.None(), CancellationToken.None));

        var span = stopped.Single();
        Assert.Multiple(() =>
        {
            Assert.That(span.OperationName, Is.EqualTo("reporting.compute"));
            Assert.That(span.Status, Is.EqualTo(ActivityStatusCode.Error));
            Assert.That(span.GetTagItem("report_type"), Is.EqualTo(type));
            Assert.That(span.Events, Is.Empty, "a refusal's sentence may quote a parameter value");
        });
    }
}

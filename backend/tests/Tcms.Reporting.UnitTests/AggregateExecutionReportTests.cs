using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Http.Telemetry;
using Tcms.Tenancy;

namespace Tcms.Reporting.UnitTests;

/// <summary>The aggregate report's registration and span; what it computes is proven against a database.</summary>
[TestFixture]
public sealed class AggregateExecutionReportTests
{
    private static readonly Guid Company = new("00000000-0000-7000-8000-000000000001");
    private static readonly Guid Project = new("00000000-0000-7000-8000-000000000002");

    [Test]
    public async Task Should_BeOneInstanceUnderBothInterfaces_When_Registered()
    {
        await using var provider = ReportingServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var report = scope.ServiceProvider.GetRequiredService<IAggregateExecutionReport>();
        var computations = scope.ServiceProvider.GetRequiredService<ReportComputations>();

        Assert.Multiple(() =>
        {
            Assert.That(computations.Supported, Does.Contain("aggregate_execution"));
            Assert.That(computations.Require("aggregate_execution"), Is.SameAs(report));
            Assert.That(report.Freshness, Is.EqualTo(DataFreshness.Projected));
            Assert.That(report.Description, Does.StartWith("Executions across a selection"));
            Assert.That(scope.ServiceProvider.GetRequiredService<ReportTypes>().Refusal("aggregate_execution"), Is.Null);
            Assert.That(scope.ServiceProvider.GetRequiredService<ReportHeaders>(), Is.Not.Null);
        });
    }

    [Test]
    public async Task Should_MarkTheComputeSpanFailed_When_TheParametersAreRefused()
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
        var report = scope.ServiceProvider.GetRequiredService<IAggregateExecutionReport>();

        Assert.CatchAsync<ArgumentException>(() => report.ComputeAsync(
            Project, ReportParameters.Parse("""{"policy":"NEWEST"}"""), CancellationToken.None));

        var span = stopped.Single();
        Assert.Multiple(() =>
        {
            Assert.That(span.OperationName, Is.EqualTo("reporting.compute"));
            Assert.That(span.Status, Is.EqualTo(ActivityStatusCode.Error));
            Assert.That(span.GetTagItem("report_type"), Is.EqualTo("aggregate_execution"));
            Assert.That(span.GetTagItem(TelemetryAttributes.CompanyId), Is.EqualTo(Company));
            Assert.That(span.GetTagItem(TelemetryAttributes.ProjectId), Is.EqualTo(Project));
        });
    }
}

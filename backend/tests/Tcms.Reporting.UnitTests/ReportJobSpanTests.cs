using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Http.Telemetry;
using Tcms.Tenancy;

namespace Tcms.Reporting.UnitTests;

/// <summary>The request's span, and the refusal both halves of the pipeline give a scope with no company.</summary>
[TestFixture]
public sealed class ReportJobSpanTests
{
    private static readonly Guid Company = new("00000000-0000-7000-8000-000000000001");
    private static readonly Guid Project = new("00000000-0000-7000-8000-000000000002");

    [Test]
    public async Task Should_MarkTheRequestSpanFailed_When_TheDatabaseIsUnreachable()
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
        var jobs = scope.ServiceProvider.GetRequiredService<IReportJobService>();

        Assert.CatchAsync(() => jobs.RequestAsync(
            Guid.Empty, Project, null, "run_summary", "MD", null, null, CancellationToken.None));

        var span = stopped.Single();
        Assert.Multiple(() =>
        {
            Assert.That(span.OperationName, Is.EqualTo("reporting.job.request"));
            Assert.That(span.Status, Is.EqualTo(ActivityStatusCode.Error));
            Assert.That(span.GetTagItem(TelemetryAttributes.CompanyId), Is.EqualTo(Company));
            Assert.That(span.GetTagItem(TelemetryAttributes.ProjectId), Is.EqualTo(Project));
        });
    }

    [Test]
    public async Task Should_Refuse_When_NoCompanyIsInContext()
    {
        await using var provider = ReportingServices.Build();
        await using var scope = provider.CreateAsyncScope();
        var jobs = scope.ServiceProvider.GetRequiredService<IReportJobService>();
        var runner = scope.ServiceProvider.GetRequiredService<IReportJobRunner>();

        Assert.Multiple(() =>
        {
            Assert.ThrowsAsync<CompanyContextMissingException>(() => jobs.RequestAsync(
                Guid.Empty, Project, null, "run_summary", "MD", null, null, CancellationToken.None));
            Assert.ThrowsAsync<CompanyContextMissingException>(() => runner.RunPendingJobsAsync(CancellationToken.None));
        });
    }
}

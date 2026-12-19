using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Http.Telemetry;
using Tcms.Tenancy;

namespace Tcms.Reporting.UnitTests;

/// <summary>Plan 031 §4's two refresh spans, over a database that is not there: the failure is the caller's and marks the span.</summary>
[TestFixture]
public sealed class RefreshSpanTests
{
    private static readonly Guid Company = new("00000000-0000-7000-8000-000000000001");

    [TestCase("reporting.facts.refresh", typeof(IExecutionFactRefresh))]
    [TestCase("reporting.rollups.refresh", typeof(IRollupRefresh))]
    public async Task Should_MarkTheSpanFailed_When_TheDatabaseIsUnreachable(string name, Type refresh)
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
        var service = scope.ServiceProvider.GetRequiredService(refresh);

        Assert.CatchAsync(() => service is IExecutionFactRefresh facts
            ? facts.RefreshAsync(CancellationToken.None)
            : ((IRollupRefresh)service).RefreshAsync(CancellationToken.None));

        var span = stopped.Single();
        Assert.Multiple(() =>
        {
            Assert.That(span.OperationName, Is.EqualTo(name));
            Assert.That(span.Status, Is.EqualTo(ActivityStatusCode.Error));
            Assert.That(span.GetTagItem(TelemetryAttributes.CompanyId), Is.EqualTo(Company));
        });
    }
}

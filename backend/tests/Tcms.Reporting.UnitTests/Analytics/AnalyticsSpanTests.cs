using System.Diagnostics;
using Microsoft.Extensions.Time.Testing;
using Tcms.Http.Telemetry;
using Tcms.Reporting.Analytics;

namespace Tcms.Reporting.UnitTests.Analytics;

/// <summary>Plan 031 §4's three analytics spans.</summary>
[TestFixture]
public sealed class AnalyticsSpanTests
{
    private static readonly Guid Company = new("00000000-0000-7000-8000-000000000001");

    [TestCase("reporting.analytics.burn_up")]
    [TestCase("reporting.analytics.cycle_time")]
    [TestCase("reporting.analytics.flow")]
    public async Task Should_CarryTheCompanyAndProject_When_Computed(string name)
    {
        var project = Guid.CreateVersion7();
        var stopped = new List<Activity>();
        using var listener = Listening(stopped);

        await ComputeAsync(name, project, new AnalyticsFacts());

        var span = stopped.Single(activity => project.Equals(activity.GetTagItem(TelemetryAttributes.ProjectId)));
        Assert.Multiple(() =>
        {
            Assert.That(span.OperationName, Is.EqualTo(name));
            Assert.That(span.GetTagItem(TelemetryAttributes.CompanyId), Is.EqualTo(Company));
            Assert.That(span.Status, Is.EqualTo(ActivityStatusCode.Unset));
        });
    }

    [Test]
    public void Should_MarkTheSpanFailed_When_TheReadFails()
    {
        var project = Guid.CreateVersion7();
        var stopped = new List<Activity>();
        using var listener = Listening(stopped);

        Assert.ThrowsAsync<InvalidOperationException>(() => AnalyticsTrace.RunAsync<object>(
            "reporting.analytics.flow",
            Company,
            project,
            () => throw new InvalidOperationException("no database"),
            CancellationToken.None));

        var span = stopped.Single(activity => project.Equals(activity.GetTagItem(TelemetryAttributes.ProjectId)));
        Assert.That(span.Status, Is.EqualTo(ActivityStatusCode.Error));
    }

    [Test]
    public void Should_LeaveTheSpanUnmarked_When_TheCallerCancels()
    {
        var project = Guid.CreateVersion7();
        var stopped = new List<Activity>();
        using var listener = Listening(stopped);
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();

        Assert.ThrowsAsync<OperationCanceledException>(() => AnalyticsTrace.RunAsync<object>(
            "reporting.analytics.flow",
            Company,
            project,
            () => throw new OperationCanceledException(cancelled.Token),
            cancelled.Token));

        var span = stopped.Single(activity => project.Equals(activity.GetTagItem(TelemetryAttributes.ProjectId)));
        Assert.That(span.Status, Is.EqualTo(ActivityStatusCode.Unset));
    }

    private static Task ComputeAsync(string name, Guid project, AnalyticsFacts facts)
    {
        var time = new FakeTimeProvider();
        return name switch
        {
            "reporting.analytics.burn_up" =>
                BurnUpService.ComputeAsync(facts, time, Company, project, Guid.CreateVersion7(), CancellationToken.None),
            "reporting.analytics.cycle_time" =>
                CycleTimeService.ComputeAsync(facts, time, Company, project, 30, CancellationToken.None),
            _ => FlowService.ComputeAsync(facts, time, Company, project, 8, CancellationToken.None),
        };
    }

    private static ActivityListener Listening(List<Activity> stopped)
    {
        var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == "Tcms.Reporting",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = stopped.Add,
        };
        ActivitySource.AddActivityListener(listener);
        return listener;
    }
}

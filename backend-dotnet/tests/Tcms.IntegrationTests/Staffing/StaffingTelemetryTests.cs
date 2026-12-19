using System.Diagnostics;
using System.Diagnostics.Metrics;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Http.Telemetry;
using Tcms.IntegrationTests.Harness;
using Tcms.Staffing;
using Tcms.Tenancy;
using AllocationView = Tcms.Http.Contract.Allocation;

namespace Tcms.IntegrationTests.Staffing;

/// <summary>
/// The signals of plan 032 §4: <c>staffing.allocation.write</c>, <c>staffing.capacity.read</c> and the conflict counter. Alone in its
/// run, because the counter carries no tag that would tell one fixture's refusal from another's.
/// </summary>
[TestFixture]
[Category("DotnetOnly")]
[NonParallelizable]
public sealed class StaffingTelemetryTests : DotnetOnlyTest
{
    private static readonly DateOnly Mon = new(2026, 9, 7);
    private static readonly DateOnly Fri = new(2026, 9, 11);

    private readonly List<(string Span, object? Outcome, object? Project)> spans = [];
    private readonly List<(long Value, int Tags)> conflicts = [];
    private ActivityListener activities = null!;
    private MeterListener meters = null!;
    private Guid company;
    private Guid project;
    private Guid admin;

    [SetUp]
    public async Task ListenAsync()
    {
        company = await Seed.CompanyAsync(Cancellation);
        project = await Seed.TrackerProjectAsync(company, "SIG", "Signal Project", Cancellation);
        admin = await Seed.TrackerMemberAsync(company, "Ada Admin", RoleIds.ProjectManager, [project], Cancellation);
        spans.Clear();
        conflicts.Clear();
        activities = new ActivityListener
        {
            ShouldListenTo = source => source.Name == "Tcms.Staffing",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = span => spans.Add((
                span.OperationName,
                span.GetTagItem(TelemetryAttributes.Outcome),
                span.GetTagItem(TelemetryAttributes.ProjectId))),
        };
        ActivitySource.AddActivityListener(activities);
        meters = new MeterListener
        {
            InstrumentPublished = (instrument, listener) =>
            {
                if (instrument.Name == "tcms.staffing.allocation.conflicts")
                {
                    listener.EnableMeasurementEvents(instrument);
                }
            },
        };
        meters.SetMeasurementEventCallback<long>((_, value, tags, _) => conflicts.Add((value, tags.Length)));
        meters.Start();
    }

    [TearDown]
    public void StopListening()
    {
        activities.Dispose();
        meters.Dispose();
    }

    [Test]
    public async Task Should_SayHowEachWriteEndedAndCountTheRefusal_When_TheSameDaysAreAllocatedTwice()
    {
        await AllocateAsync();
        await AllocateAsync();

        Assert.Multiple(() =>
        {
            Assert.That(spans, Is.EqualTo(new (string, object?, object?)[]
            {
                ("staffing.allocation.write", "created", project),
                ("staffing.allocation.write", "overlap", project),
            }));
            Assert.That(conflicts, Is.EqualTo(new[] { (1L, 0) }));
        });
    }

    [Test]
    public async Task Should_TraceTheRead_When_AProjectsStaffingIsAskedFor()
    {
        await InScopeAsync(provider => provider.GetRequiredService<AllocationService>()
            .StaffingOfAsync(admin, project, Mon, Fri, Cancellation));

        Assert.That(spans, Is.EqualTo(new (string, object?, object?)[] { ("staffing.capacity.read", "answered", project) }));
    }

    private Task<StaffingOutcome<AllocationView>> AllocateAsync() =>
        InScopeAsync(provider => provider.GetRequiredService<AllocationService>()
            .CreateAsync(admin, project, new AllocationBody(admin, 50, Mon, Fri, null), Cancellation));

    private async Task<T> InScopeAsync<T>(Func<IServiceProvider, Task<T>> work)
    {
        await using var scope = App.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterCompany(company);
        return await work(scope.ServiceProvider);
    }
}

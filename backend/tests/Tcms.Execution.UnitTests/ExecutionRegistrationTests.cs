using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Tcms.Execution.Defects;
using Tcms.Execution.Schedules;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Execution.UnitTests;

/// <summary><c>AddTcmsExecution()</c> adds the twelve <c>execution</c> tables of plan 028 §1 to <c>TcmsDbContext</c>'s model.</summary>
[TestFixture]
public sealed class ExecutionRegistrationTests
{
    [Test]
    public async Task Should_MapTheExecutionTables_When_TheModuleIsRegistered()
    {
        await using var provider = ExecutionServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var tables = scope.ServiceProvider.GetRequiredService<TcmsDbContext>().Model.GetEntityTypes()
            .Where(entity => entity.ClrType.Assembly == typeof(ExecutionServiceCollectionExtensions).Assembly)
            .Select(entity => entity.GetTableName());

        Assert.That(tables, Is.EquivalentTo(new[]
        {
            "automation_key_mapping", "configuration", "defect_link", "evidence", "ingestion_job", "plan_scope_item",
            "run_schedule", "step_result", "test_execution", "test_plan", "test_plan_version", "test_run",
        }));
    }

    [Test]
    public async Task Should_AnswerThePlanPortsAndCaseReads_When_TheModuleIsRegistered()
    {
        await using var provider = ExecutionServices.Build();
        await using var scope = provider.CreateAsyncScope();
        var services = scope.ServiceProvider;

        Assert.Multiple(() =>
        {
            Assert.That(services.GetRequiredService<ICaseFacts>(), Is.InstanceOf<CaseFacts>());
            Assert.That(services.GetServices<IReviewSubjectDirectory>().Select(found => found.GetType()), Is.EqualTo(new[] { typeof(PlanReviewSubjects) }));
            Assert.That(services.GetServices<IReviewImpactSource>().Select(found => found.GetType()), Is.EqualTo(new[] { typeof(PlanRunGateImpact) }));
        });
    }

    [Test]
    public async Task Should_HandleFiledTrackerIssues_When_TheModuleIsRegistered()
    {
        await using var provider = ExecutionServices.Build();

        var handled = provider.GetServices<OutboxHandlerRegistration>()
            .Select(registration => (registration.EventType, registration.HandlerType));

        Assert.That(handled, Is.EqualTo(new[] { (OutboxEvents.TrackerIssueCreated, typeof(TrackerDefectLinkBackstop)) }));
    }

    [Test]
    public async Task Should_HostTheFiringJob_When_TheModuleIsRegistered()
    {
        await using var provider = ExecutionServices.Build();
        await using var scope = provider.CreateAsyncScope();

        Assert.Multiple(() =>
        {
            Assert.That(provider.GetServices<IHostedService>(), Has.Some.TypeOf<RunScheduleJob>());
            Assert.That(provider.GetRequiredService<IRunSchedulePass>(), Is.TypeOf<RunSchedulePass>());
            Assert.That(scope.ServiceProvider.GetRequiredService<IRunScheduleFiring>(), Is.TypeOf<RunScheduleFiring>());
            Assert.That(provider.GetRequiredService<IOptions<RunScheduleOptions>>().Value.Enabled, Is.True, "on unless switched off");
        });
    }
}

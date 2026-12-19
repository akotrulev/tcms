using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Billing;
using Tcms.Http.Telemetry;
using Tcms.IntegrationTests.Harness;
using Tcms.Tenancy;

namespace Tcms.IntegrationTests.Billing;

/// <summary>The signal of plan 032 §4: <c>billing.budget.burn</c>, which carries ids and an outcome and no figure.</summary>
[TestFixture]
[Category("DotnetOnly")]
[NonParallelizable]
public sealed class BillingTelemetryTests : DotnetOnlyTest
{
    private readonly List<(string Span, object? Outcome, object? Project, string Tags)> spans = [];
    private ActivityListener activities = null!;
    private Guid company;
    private Guid project;
    private Guid manager;
    private Guid outsider;

    [SetUp]
    public async Task ListenAsync()
    {
        company = await Seed.CompanyAsync(Cancellation);
        project = await Seed.TrackerProjectAsync(company, "BSIG", "Signal Project", Cancellation);
        manager = await Seed.TrackerMemberAsync(company, "Pam Manager", RoleIds.ProjectManager, [project], Cancellation);
        outsider = await Seed.TrackerMemberAsync(company, "Otto Outsider", Cancellation);
        spans.Clear();
        activities = new ActivityListener
        {
            ShouldListenTo = source => source.Name == "Tcms.Billing",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = span => spans.Add((
                span.OperationName,
                span.GetTagItem(TelemetryAttributes.Outcome),
                span.GetTagItem(TelemetryAttributes.ProjectId),
                string.Join(",", span.TagObjects.Select(tag => tag.Key).Order(StringComparer.Ordinal)))),
        };
        ActivitySource.AddActivityListener(activities);
    }

    [TearDown]
    public void StopListening() => activities.Dispose();

    [Test]
    public async Task Should_SayHowTheReadEndedAndNoFigure_When_TheBurnIsAsked()
    {
        await BurnAsync(manager, project);
        await BurnAsync(outsider, project);

        var ids = string.Join(",", new[]
        {
            TelemetryAttributes.CompanyId, TelemetryAttributes.Outcome, TelemetryAttributes.ProjectId, TelemetryAttributes.UserId,
        }.Order(StringComparer.Ordinal));
        Assert.That(spans, Is.EqualTo(new (string, object?, object?, string)[]
        {
            ("billing.budget.burn", "answered", project, ids),
            ("billing.budget.burn", "missing", project, ids),
        }));
    }

    private async Task BurnAsync(Guid user, Guid projectId)
    {
        await using var scope = App.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterCompany(company);
        await scope.ServiceProvider.GetRequiredService<BudgetService>().BurnAsync(user, projectId, Cancellation);
    }
}

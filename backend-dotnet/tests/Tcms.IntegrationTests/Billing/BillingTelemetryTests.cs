using System.Diagnostics;
using System.Diagnostics.Metrics;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Billing;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.IntegrationTests.Harness;
using Tcms.Tenancy;

namespace Tcms.IntegrationTests.Billing;

/// <summary>
/// The signals of plan 032 §4: <c>billing.budget.burn</c>, <c>billing.invoice.draft</c>, <c>billing.invoice.issue</c> and
/// <c>tcms.billing.invoices.issued</c>, which carry ids and an outcome and no figure.
/// </summary>
[TestFixture]
[Category("DotnetOnly")]
[NonParallelizable]
public sealed class BillingTelemetryTests : DotnetOnlyTest
{
    private readonly List<(string Span, object? Outcome, object? Project, string Tags)> spans = [];
    private ActivityListener activities = null!;
    private MeterListener meters = null!;
    private long issuedCount;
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
        issuedCount = 0;
        meters = new MeterListener
        {
            InstrumentPublished = (instrument, listener) =>
            {
                if (instrument.Name == "tcms.billing.invoices.issued")
                {
                    listener.EnableMeasurementEvents(instrument);
                }
            },
        };
        meters.SetMeasurementEventCallback<long>((_, measured, tags, _) =>
        {
            Assert.That(tags.ToArray(), Is.Empty);
            Interlocked.Add(ref issuedCount, measured);
        });
        meters.Start();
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
    public void StopListening()
    {
        activities.Dispose();
        meters.Dispose();
    }

    [Test]
    public async Task Should_SpanTheDraftAndTheIssueAndCountOneInvoice_When_ADraftIsIssuedOnceAndAgain()
    {
        var finance = await Seed.TrackerMemberAsync(company, "Fay Finance", Cancellation);
        await Seed.CompanyGrantAsync(company, RoleIds.Finance, finance, Cancellation);
        var client = await Seed.ClientAsync(company, "Acme Retail", "ACTIVE", Cancellation);
        await InScopeAsync(provider => provider.GetRequiredService<RateCardService>()
            .CreateAsync(finance, new RateCardBody(client, "EUR", []), Cancellation));
        var body = new InvoiceDraftBody(client, new DateOnly(2026, 8, 1), new DateOnly(2026, 8, 31), null);
        spans.Clear();

        var drafted = (BillingOutcome<InvoiceDetail>.Written)await InScopeAsync(provider =>
            provider.GetRequiredService<InvoiceService>().DraftAsync(finance, body, Cancellation));
        await InScopeAsync(provider => provider.GetRequiredService<InvoiceService>().DraftAsync(outsider, body, Cancellation));
        for (var attempt = 0; attempt < 2; attempt++)
        {
            await InScopeAsync(provider => provider.GetRequiredService<InvoiceService>()
                .IssueAsync(finance, drafted.Value.Invoice.Id, Cancellation));
        }

        var ids = string.Join(",", new[]
        {
            TelemetryAttributes.CompanyId, TelemetryAttributes.Outcome, TelemetryAttributes.UserId,
        }.Order(StringComparer.Ordinal));
        Assert.Multiple(() =>
        {
            Assert.That(
                spans.Where(span => span.Span.StartsWith("billing.invoice.", StringComparison.Ordinal))
                    .Select(span => (span.Span, span.Outcome, span.Tags)),
                Is.EqualTo(new (string, object?, string)[]
                {
                    ("billing.invoice.draft", "written", ids),
                    ("billing.invoice.draft", "forbidden", ids),
                    ("billing.invoice.issue", "written", ids),
                    ("billing.invoice.issue", "conflict", ids),
                }));
            Assert.That(issuedCount, Is.EqualTo(1));
        });
    }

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

    private async Task<T> InScopeAsync<T>(Func<IServiceProvider, Task<T>> work)
    {
        await using var scope = App.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterCompany(company);
        return await work(scope.ServiceProvider);
    }

    private async Task BurnAsync(Guid user, Guid projectId)
    {
        await using var scope = App.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterCompany(company);
        await scope.ServiceProvider.GetRequiredService<BudgetService>().BurnAsync(user, projectId, Cancellation);
    }
}

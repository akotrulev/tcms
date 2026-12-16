using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy.Jobs;

namespace Tcms.Tenancy.UnitTests;

/// <summary>Plan 026 O2: <c>job.company</c> per company run, and <c>tcms.job.company.failed</c> per company that failed.</summary>
[TestFixture]
public sealed class CompanyJobScopeTelemetryTests
{
    private static readonly Guid Acme = Guid.Parse("0193f000-0000-7000-8000-00000000b001");
    private static readonly Guid Globex = Guid.Parse("0193f000-0000-7000-8000-00000000b002");

    [Test]
    public async Task Should_OpenAJobCompanySpanPerCompany_When_TheLoopRuns()
    {
        using var capture = new TelemetryCapture();
        await using var provider = TenancyServices.Build();
        var jobs = provider.GetRequiredService<CompanyJobScope>();
        var inside = new List<string?>();

        await jobs.RunEachAsync([Acme, Globex], (_, _) =>
        {
            inside.Add(Activity.Current?.DisplayName);
            return Task.CompletedTask;
        }, CancellationToken.None);

        var spans = capture.Spans.Where(span => span.DisplayName == "job.company").ToList();
        Assert.Multiple(() =>
        {
            Assert.That(spans.Select(span => span.GetTagItem("tcms.company.id")), Is.EqualTo(new object[] { Acme, Globex }));
            Assert.That(spans.Select(span => span.Source.Name).Distinct(), Is.EqualTo(new[] { "Tcms.Tenancy" }));
            Assert.That(spans.Select(span => span.Status), Is.All.EqualTo(ActivityStatusCode.Unset));
            Assert.That(inside, Is.All.EqualTo("job.company"), "the work runs inside its company's span, so its own spans nest there");
        });
    }

    [Test]
    public async Task Should_FailTheSpanAndCountTheCompanyWithoutItsId_When_OneCompanyFails()
    {
        using var capture = new TelemetryCapture();
        await using var provider = TenancyServices.Build();
        var jobs = provider.GetRequiredService<CompanyJobScope>();

        await jobs.RunEachAsync(
            [Acme, Globex],
            (services, _) => services.GetRequiredService<ICompanyContext>().CompanyId == Globex
                ? throw new TimeoutException("lock timeout")
                : Task.CompletedTask,
            CancellationToken.None);

        var failed = capture.Spans.Single(span => span.DisplayName == "job.company" && Equals(span.GetTagItem("tcms.company.id"), Globex));
        var points = capture.Points("tcms.job.company.failed");
        Assert.Multiple(() =>
        {
            Assert.That(failed.Status, Is.EqualTo(ActivityStatusCode.Error));
            Assert.That(failed.StatusDescription, Is.EqualTo(nameof(TimeoutException)));
            Assert.That(failed.Events.Select(e => e.Name), Does.Contain("exception"));
            Assert.That(points.Sum(point => point.Value), Is.EqualTo(1));
            Assert.That(points.SelectMany(point => point.Tags.Keys), Is.Empty, "a metric never carries the company id");
        });
    }

    [Test]
    public async Task Should_LeaveTheSpanUnfailedAndCountNothing_When_ShutdownEndsTheWork()
    {
        using var capture = new TelemetryCapture();
        await using var provider = TenancyServices.Build();
        var jobs = provider.GetRequiredService<CompanyJobScope>();
        using var shutdown = new CancellationTokenSource();

        Assert.ThrowsAsync<OperationCanceledException>(() => jobs.RunEachAsync(
            [Acme],
            async (_, token) =>
            {
                await shutdown.CancelAsync();
                token.ThrowIfCancellationRequested();
            },
            shutdown.Token));

        Assert.Multiple(() =>
        {
            Assert.That(capture.Spans.Single(span => span.DisplayName == "job.company").Status, Is.EqualTo(ActivityStatusCode.Unset));
            Assert.That(capture.Points("tcms.job.company.failed").Sum(point => point.Value), Is.Zero);
        });
    }

    [Test]
    public async Task Should_FailTheSpan_When_WorkRunInOneCompanyThrows()
    {
        using var capture = new TelemetryCapture();
        await using var provider = TenancyServices.Build();
        var jobs = provider.GetRequiredService<CompanyJobScope>();

        Assert.ThrowsAsync<InvalidOperationException>(() => jobs.RunInCompanyAsync(
            Acme, (_, _) => throw new InvalidOperationException("handler failed"), CancellationToken.None));

        Assert.Multiple(() =>
        {
            Assert.That(capture.Spans.Single(span => span.DisplayName == "job.company").Status, Is.EqualTo(ActivityStatusCode.Error));
            Assert.That(capture.Points("tcms.job.company.failed").Sum(point => point.Value), Is.Zero,
                "a direct run's failure is its caller's to count — the outbox counts its own");
        });
    }
}

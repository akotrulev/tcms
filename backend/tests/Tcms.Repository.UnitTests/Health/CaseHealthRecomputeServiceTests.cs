using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Tcms.Repository.Health;
using Tcms.Tenancy;

namespace Tcms.Repository.UnitTests.Health;

/// <summary>
/// What the recompute does around its SQL without a database: it needs a company, it names its trigger on the span, and a failure marks the span and reaches the
/// caller (the per-company catch is <c>CompanyJobScope</c>'s). The statements themselves are Q7's acceptance tests, against a real Postgres.
/// </summary>
[TestFixture]
public sealed class CaseHealthRecomputeServiceTests
{
    private static readonly Guid Company = Guid.Parse("0193f000-0000-7000-8000-00000000c001");

    [Test]
    public async Task Should_Refuse_When_NoCompanyIsInContext()
    {
        await using var provider = RepositoryServices.Build();
        await using var scope = provider.CreateAsyncScope();

        Assert.That(
            () => scope.ServiceProvider.GetRequiredService<ICaseHealthRecompute>().RecomputeAsync(HealthTrigger.Schedule, CancellationToken.None),
            Throws.InstanceOf<CompanyContextMissingException>(),
            "a recompute with no company would read zero rows under row-level security and report success");
    }

    [Test]
    public async Task Should_MarkTheSpanFailedAndRethrow_When_TheDatabaseIsUnreachable()
    {
        var spans = new List<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == "Tcms.Repository",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = spans.Add,
        };
        ActivitySource.AddActivityListener(listener);
        await using var provider = RepositoryServices.Build();
        await using var scope = provider.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterCompany(Company);

        Assert.That(
            () => scope.ServiceProvider.GetRequiredService<ICaseHealthRecompute>().RecomputeAsync(HealthTrigger.LinksChanged, CancellationToken.None),
            Throws.Exception);

        var span = spans.Single(candidate => candidate.OperationName == "repository.health.recompute");
        Assert.Multiple(() =>
        {
            Assert.That(span.Status, Is.EqualTo(ActivityStatusCode.Error));
            Assert.That(span.GetTagItem("trigger"), Is.EqualTo("links_changed"));
            Assert.That(span.GetTagItem("tcms.company.id"), Is.EqualTo(Company));
        });
    }

    [Test]
    public async Task Should_RethrowShutdownUnmarked_When_TheRecomputeIsCancelled()
    {
        await using var provider = RepositoryServices.Build();
        await using var scope = provider.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterCompany(Company);
        using var stopping = new CancellationTokenSource();
        await stopping.CancelAsync();

        Assert.That(
            () => scope.ServiceProvider.GetRequiredService<ICaseHealthRecompute>().RecomputeAsync(HealthTrigger.Schedule, stopping.Token),
            Throws.InstanceOf<OperationCanceledException>());
    }

    [Test]
    public async Task Should_RunAsTheSchedule_When_NoTriggerIsNamed()
    {
        var recompute = Substitute.For<ICaseHealthRecompute>();
        recompute.RecomputeAsync(Arg.Any<HealthTrigger>(), Arg.Any<CancellationToken>()).Returns(7);

        var written = await CaseHealthRecomputeExtensions.RecomputeAsync(recompute, CancellationToken.None);

        Assert.That(written, Is.EqualTo(7));
        await recompute.Received(1).RecomputeAsync(HealthTrigger.Schedule, CancellationToken.None);
    }

    [Test]
    public async Task Should_RecomputeOnceWithTheEventsTrigger_When_ResultsChangedIsDelivered()
    {
        var recompute = Substitute.For<ICaseHealthRecompute>();
        var message = new OutboxMessage(Company, "company", null, OutboxEvents.ResultsChanged, "{}");

        await new HealthRecomputeOnResultsChanged(recompute).HandleAsync(message, new RecomputeRequest(), CancellationToken.None);

        await recompute.Received(1).RecomputeAsync(HealthTrigger.ResultsChanged, CancellationToken.None);
    }

    [Test]
    public async Task Should_RecomputeOnceWithTheEventsTrigger_When_LinksChangedIsDelivered()
    {
        var recompute = Substitute.For<ICaseHealthRecompute>();
        var message = new OutboxMessage(Company, "company", null, OutboxEvents.DocLinksChanged, "{}");

        await new HealthRecomputeOnLinksChanged(recompute).HandleAsync(message, new RecomputeRequest(), CancellationToken.None);

        await recompute.Received(1).RecomputeAsync(HealthTrigger.LinksChanged, CancellationToken.None);
    }

    [Test]
    public async Task Should_FailThePass_When_TheCompanyListIsUnreadable()
    {
        await using var provider = RepositoryServices.Build();
        var pass = ActivatorUtilities.CreateInstance<CaseHealthPass>(provider);

        Assert.That(() => pass.RunAsync(CancellationToken.None), Throws.Exception, "the job's guard catches this; a pass that swallowed it would report a clean hour");
    }
}

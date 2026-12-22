using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Tcms.Assist.Jobs;
using Tcms.Tenancy;

namespace Tcms.Assist.UnitTests;

/// <summary>What queues writing jobs (plan 044), and that the module registers the kind and its handlers.</summary>
[TestFixture]
public sealed class WritePackRequestedHandlerTests
{
    private static readonly Guid Project = Guid.Parse("0193f000-0000-7000-8000-0000000b4411");
    private static readonly Guid Release = Guid.Parse("0193f000-0000-7000-8000-0000000b4412");

    private static readonly PackWriteRequested TwoParts =
        new(Project, Release, [new PackWritePart(null, 1), new PackWritePart(null, 2)], null, true);

    [Test]
    public async Task Should_QueueAJobForEachPart_When_AiIsOn()
    {
        var jobs = Substitute.For<IAiJobs>();

        await Handler(jobs, enabled: true).HandleAsync(null!, TwoParts, CancellationToken.None);

        var queued = jobs.ReceivedCalls().Select(call => (AiJobRequest)call.GetArguments()[0]!);
        Assert.That(queued.Select(job => job.SubjectKey), Is.EqualTo(new[] { "none:1", "none:2" }));
    }

    [Test]
    public async Task Should_QueueNothing_When_AiIsOff()
    {
        var jobs = Substitute.For<IAiJobs>();

        await Handler(jobs, enabled: false).HandleAsync(null!, TwoParts, CancellationToken.None);

        Assert.That(jobs.ReceivedCalls(), Is.Empty);
    }

    [Test]
    public async Task Should_RegisterTheKindAndItsHandlers_When_TheModuleIsAdded()
    {
        await using var provider = AssistServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var kinds = scope.ServiceProvider.GetServices<IAiJobKind>().Select(kind => kind.Name);
        var handled = provider.GetServices<OutboxHandlerRegistration>().Select(registration => registration.EventType);

        Assert.Multiple(() =>
        {
            Assert.That(kinds, Does.Contain("pack.write"));
            Assert.That(handled, Does.Contain("tracker.pack_write_requested"));
            Assert.That(handled, Does.Contain("tracker.pack_write_cancelled"));
        });
    }

    private static WritePackRequestedHandler Handler(IAiJobs jobs, bool enabled) => new(
        jobs, Options.Create(new AssistOptions { Enabled = enabled }), NullLogger<WritePackRequestedHandler>.Instance);
}

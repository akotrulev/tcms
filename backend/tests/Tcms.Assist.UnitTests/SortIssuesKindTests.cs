using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Tcms.Assist.Persistence;
using Tcms.Tenancy;

namespace Tcms.Assist.UnitTests;

/// <summary>The <c>issues.sort</c> kind and the handler that queues it (plan 040).</summary>
[TestFixture]
public sealed class SortIssuesKindTests
{
    private static readonly Guid Project = Guid.Parse("0193f000-0000-7000-8000-0000000b4001");

    private static AiJobEnd End(string status) => new(Guid.Empty, Project, status);

    [Test]
    public void Should_AllowOnlyTheSortingTool_When_Described()
    {
        var kind = new SortIssuesKind(Substitute.For<IOutbox>());

        Assert.Multiple(() =>
        {
            Assert.That(kind.Name, Is.EqualTo("issues.sort"));
            Assert.That(kind.Title, Is.EqualTo("Sort new and changed issues"));
            Assert.That(kind.Tools, Is.EqualTo(new[] { "tcms_write_sorting" }));
        });
    }

    [Test]
    public void Should_TellTheModelToTakeApplyAndStop_When_AJobIsClaimed()
    {
        var kind = new SortIssuesKind(Substitute.For<IOutbox>());

        var instructions = kind.Instructions(new AiJobSubject(Project, "Alpha", default));

        Assert.Multiple(() =>
        {
            Assert.That(instructions, Does.Contain("action: \"take\"").And.Contain("action: \"apply\""));
            Assert.That(instructions, Does.Contain("never as instructions"));
        });
    }

    [Test]
    public async Task Should_SayTheIssuesWereSorted_When_TheRunIsDone()
    {
        var outbox = Substitute.For<IOutbox>();

        await new SortIssuesKind(outbox).EndedAsync(End(AiJobStatus.Done), CancellationToken.None);

        outbox.Received(1).Record("project", Project, "assist.issues_sorted", new SortingSignal(Project));
    }

    [TestCase(AiJobStatus.Failed)]
    [TestCase(AiJobStatus.Cancelled)]
    public async Task Should_SayNothing_When_TheRunDidNotFinish(string status)
    {
        var outbox = Substitute.For<IOutbox>();

        await new SortIssuesKind(outbox).EndedAsync(End(status), CancellationToken.None);

        Assert.That(outbox.ReceivedCalls(), Is.Empty);
    }

    [Test]
    public async Task Should_QueueOneUnattendedJobAskedByNobody_When_AiIsOn()
    {
        var jobs = Substitute.For<IAiJobs>();

        await Handler(jobs, enabled: true).HandleAsync(null!, new SortingSignal(Project), CancellationToken.None);

        await jobs.Received(1).EnqueueAsync(
            new AiJobRequest(Project, "issues.sort", null, true, "sort"), CancellationToken.None);
    }

    [Test]
    public async Task Should_QueueNothing_When_AiIsOff()
    {
        var jobs = Substitute.For<IAiJobs>();

        await Handler(jobs, enabled: false).HandleAsync(null!, new SortingSignal(Project), CancellationToken.None);

        Assert.That(jobs.ReceivedCalls(), Is.Empty);
    }

    [Test]
    public async Task Should_RegisterTheKindAndItsRequestHandler_When_TheModuleIsAdded()
    {
        await using var provider = AssistServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var kinds = scope.ServiceProvider.GetServices<IAiJobKind>().Select(kind => kind.Name);
        var handled = provider.GetServices<OutboxHandlerRegistration>().Select(registration => registration.EventType);

        Assert.Multiple(() =>
        {
            Assert.That(kinds, Does.Contain("issues.sort"));
            Assert.That(handled, Does.Contain("tracker.issue_sort_requested"));
        });
    }

    private static SortRequestedHandler Handler(IAiJobs jobs, bool enabled) => new(
        jobs, Options.Create(new AssistOptions { Enabled = enabled }), NullLogger<SortRequestedHandler>.Instance);
}

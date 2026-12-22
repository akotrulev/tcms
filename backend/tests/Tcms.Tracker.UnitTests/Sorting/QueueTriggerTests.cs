using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Tenancy;
using Tcms.Tracker.Issues;
using Tcms.Tracker.PullRequests;
using Tcms.Tracker.Sorting;
using Tcms.Tracker.UnitTests.Issues;
using IssueRow = Tcms.Tracker.Persistence.Issue;

namespace Tcms.Tracker.UnitTests.Sorting;

/// <summary>What a request records, and which pull request changes make one (plan 040 AC2).</summary>
[TestFixture]
public sealed class QueueTriggerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);

    private readonly List<(string Aggregate, Guid? Id, string Type, string Payload)> recorded = [];
    private IOutbox outbox = null!;

    [SetUp]
    public void RecordWhatIsAnnounced()
    {
        recorded.Clear();
        outbox = Substitute.For<IOutbox>();
        outbox.When(box => box.Record(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<string>(), Arg.Any<SortingSignal>()))
            .Do(call => recorded.Add((
                call.ArgAt<string>(0), call.ArgAt<Guid?>(1), call.ArgAt<string>(2),
                JsonSerializer.Serialize(call.ArgAt<SortingSignal>(3), TcmsJson.Options))));
    }

    private static IssueRow Issue(Guid projectId = default) => IssueRow.Create(
        default, default, projectId, "ACME-1", 1, default, default, null,
        new IssueEdit("Refunds fail", null, [], Priority.MEDIUM, null, null, null, null, null),
        IssuePlacement.None, false, default, null, IssueRows.Filed);

    private static ReleaseSlot Release(ReleaseStatus status) => new(Guid.Empty, Guid.Empty, "1.0.0", status);

    [Test]
    public void Should_RecordTheProjectsRequest_When_AnIssueIsMarked()
    {
        var projectId = Guid.Parse("0193f000-0000-7000-8000-0000000b4001");

        SortRequest.Mark(Issue(projectId), null, Now, outbox);

        Assert.That(recorded, Is.EqualTo(new[]
        {
            ("project", (Guid?)projectId, "tracker.issue_sort_requested", $"{{\"projectId\":\"{projectId:D}\"}}"),
        }));
    }

    [TestCase(ReleaseStatus.CUT)]
    [TestCase(ReleaseStatus.CLOSED)]
    public void Should_RecordNothing_When_TheReleaseIsFrozen(ReleaseStatus status)
    {
        SortRequest.Mark(Issue(), Release(status), Now, outbox);

        Assert.That(recorded, Is.Empty);
    }

    [Test]
    public void Should_RecordOncePerProjectAndCountTheNewlyWaiting_When_ManyAreMarked()
    {
        var alpha = Guid.Parse("0193f000-0000-7000-8000-0000000b4001");
        var beta = Guid.Parse("0193f000-0000-7000-8000-0000000b4002");
        var already = Issue(alpha);
        SortRequest.Mark(already, null, Now, outbox);
        recorded.Clear();

        var started = SortRequest.MarkAll(
            [(already, null), (Issue(alpha), null), (Issue(beta), null), (Issue(beta), Release(ReleaseStatus.CUT))], Now, outbox);

        Assert.Multiple(() =>
        {
            Assert.That(started, Is.EqualTo(2));
            Assert.That(recorded.Select(entry => entry.Id), Is.EquivalentTo(new Guid?[] { alpha, beta }));
        });
    }

    [Test]
    public void Should_RecordNothing_When_NoIssueIsMarked()
    {
        var started = SortRequest.MarkAll([], Now, outbox);

        Assert.That((started, recorded.Count), Is.EqualTo((0, 0)));
    }

    [TestCase(null, false)]
    [TestCase(PullRequestState.OPEN, false)]
    [TestCase(PullRequestState.OPEN, true)]
    public void Should_ReadAsAMerge_When_ADeliveringPullRequestMerges(PullRequestState? was, bool fromFork)
    {
        var before = was is { } state ? new LinkSeen(state, true) : null;

        var step = PullRequestRules.StepOf(before, new LinkSeen(PullRequestState.MERGED, true), fromFork);

        Assert.That(step, Is.EqualTo(LinkStep.Merged));
    }

    [TestCase(PullRequestState.OPEN, true)]
    [TestCase(PullRequestState.CLOSED, true)]
    [TestCase(PullRequestState.MERGED, false)]
    public void Should_NotReadAsAMerge_When_TheChangeIsAnyOther(PullRequestState state, bool delivers) =>
        Assert.That(
            PullRequestRules.StepOf(new LinkSeen(PullRequestState.OPEN, true), new LinkSeen(state, delivers), false),
            Is.Not.EqualTo(LinkStep.Merged));

    [Test]
    public void Should_HandleTheFinishedRun_When_TheModuleIsRegistered()
    {
        using var provider = TrackerServices.Build();

        var registered = provider.GetServices<OutboxHandlerRegistration>()
            .Where(registration => registration.EventType == "assist.issues_sorted");

        Assert.That(registered.Count(), Is.EqualTo(1));
    }
}

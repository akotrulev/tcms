using System.Diagnostics;
using System.Diagnostics.Metrics;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Tcms.Http.Contract;
using Tcms.Integration.Notifications;
using Tcms.Tenancy;

namespace Tcms.Integration.UnitTests.Notifications;

[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public sealed class NotificationDispatcherTests
{
    private const string Webhook = "https://hooks.slack.com/services/T0/B0/AcMeSeCrEtTaIl";

    private static readonly Guid Event = new("bd000000-0000-4000-8000-000000000001");
    private static readonly SubscribedChannel Slack = new(new("bd000000-0000-4000-8000-000000000002"), "Releases", "SLACK");
    private static readonly SubscribedChannel Teams = new(new("bd000000-0000-4000-8000-000000000003"), "War room", "TEAMS");
    private static readonly RenderedNotification Notice = new("t", "s", []);

    private readonly INotificationLedger ledger = Substitute.For<INotificationLedger>();
    private readonly INotificationChannelPort slack = Substitute.For<INotificationChannelPort>();
    private readonly INotificationChannelPort teams = Substitute.For<INotificationChannelPort>();
    private readonly NotificationDispatcher dispatcher;

    public NotificationDispatcherTests()
    {
        slack.Kind.Returns(NotificationChannelKind.SLACK);
        teams.Kind.Returns(NotificationChannelKind.TEAMS);
        ledger.SubscribedAsync(default, default!, default, default).ReturnsForAnyArgs([Slack, Teams]);
        ledger.BeginAttemptAsync(default, default, default!, default).ReturnsForAnyArgs(true);
        ledger.ResolveAsync(Slack.Id, Arg.Any<CancellationToken>()).Returns(new ChannelConfig(NotificationChannelKind.SLACK, Webhook, []));
        ledger.ResolveAsync(Teams.Id, Arg.Any<CancellationToken>()).Returns(new ChannelConfig(NotificationChannelKind.TEAMS, Webhook, []));
        dispatcher = new(ledger, [slack, teams], new CompanyContext(), NullLogger<NotificationDispatcher>.Instance);
    }

    private Task DispatchAsync(CancellationToken cancellationToken = default) =>
        dispatcher.DispatchAsync(Payloads.Project, OutboxEvents.RunCompleted, Event, 1, Notice, cancellationToken);

    [Test]
    public async Task Should_TellTheOthersAndRecordWhy_When_OneChannelFails()
    {
        slack.DeliverAsync(default!, default!, default).ThrowsAsyncForAnyArgs(new InvalidOperationException($"refused {Webhook}"));

        var failure = Assert.ThrowsAsync<NotificationDeliveryFailedException>(() => DispatchAsync());

        await ledger.Received(1).FailedAsync(Slack.Id, Event, "InvalidOperationException: refused [redacted]", Arg.Any<CancellationToken>());
        await ledger.Received(1).SucceededAsync(Teams.Id, Event, Arg.Any<CancellationToken>());
        Assert.That(failure!.Message, Does.Contain("1 channel(s): Releases.").And.Not.Contain("hooks.slack.com"));
    }

    [Test]
    public async Task Should_NotSendAgain_When_TheChannelWasAlreadyTold()
    {
        ledger.BeginAttemptAsync(Slack.Id, Event, OutboxEvents.RunCompleted, Arg.Any<CancellationToken>()).Returns(false);

        await DispatchAsync();

        await slack.DidNotReceiveWithAnyArgs().DeliverAsync(default!, default!, default);
        await teams.ReceivedWithAnyArgs(1).DeliverAsync(default!, default!, default);
    }

    [Test]
    public async Task Should_RecordAFailure_When_TheChannelWasDeletedMeanwhile()
    {
        ledger.ResolveAsync(Slack.Id, Arg.Any<CancellationToken>()).Returns((ChannelConfig?)null);

        Assert.ThrowsAsync<NotificationDeliveryFailedException>(() => DispatchAsync());

        await ledger.Received(1).FailedAsync(
            Slack.Id, Event, Arg.Is<string>(error => error.Contains("deleted", StringComparison.Ordinal)), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Should_RecordNoFailure_When_TheHostIsStopping()
    {
        using var stopping = new CancellationTokenSource();
        await stopping.CancelAsync();
        slack.DeliverAsync(default!, default!, default).ThrowsAsyncForAnyArgs(new OperationCanceledException());

        Assert.ThrowsAsync<OperationCanceledException>(() => DispatchAsync(stopping.Token));

        await ledger.DidNotReceiveWithAnyArgs().FailedAsync(default, default, default!, default);
    }

    [Test]
    public async Task Should_TagTheSpanWithKindAndEventOnly_When_Delivering()
    {
        var spans = new List<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == "Tcms.Integration",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = spans.Add,
        };
        ActivitySource.AddActivityListener(listener);
        var counted = new List<string>();
        using var meters = new MeterListener
        {
            InstrumentPublished = (instrument, subscriber) =>
            {
                if (instrument.Name == "tcms.integration.notification.deliveries")
                {
                    subscriber.EnableMeasurementEvents(instrument);
                }
            },
        };
        meters.SetMeasurementEventCallback<long>((_, value, tags, _) =>
            counted.Add($"{value} {string.Join(' ', tags.ToArray().Select(tag => $"{tag.Key}={tag.Value}"))}"));
        meters.Start();
        using var test = new Activity("test").Start();
        slack.DeliverAsync(default!, default!, default).ThrowsAsyncForAnyArgs(new InvalidOperationException("no such mailbox a@b.test"));

        Assert.ThrowsAsync<NotificationDeliveryFailedException>(() => DispatchAsync());
        await Task.CompletedTask;

        Assert.That(
            counted,
            Is.EqualTo(new[]
            {
                "1 channel_kind=slack event_type=execution.run_completed outcome=failed",
                "1 channel_kind=teams event_type=execution.run_completed outcome=sent",
            }));
        var mine = spans.Where(span => span.TraceId == test.TraceId && span.OperationName == "integration.notification.deliver").ToList();
        Assert.That(mine.Select(span => span.GetTagItem("channel_kind")), Is.EqualTo(new[] { "slack", "teams" }));
        Assert.Multiple(() =>
        {
            Assert.That(mine[0].GetTagItem("event_type"), Is.EqualTo(OutboxEvents.RunCompleted));
            Assert.That(mine[0].Status, Is.EqualTo(ActivityStatusCode.Error));
            Assert.That(mine[0].StatusDescription, Is.EqualTo("InvalidOperationException"));
            Assert.That(mine[1].Status, Is.EqualTo(ActivityStatusCode.Unset));
        });
    }
}

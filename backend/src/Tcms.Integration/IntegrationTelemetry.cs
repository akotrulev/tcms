using System.Diagnostics;
using System.Diagnostics.Metrics;
using Tcms.Http.Telemetry;

namespace Tcms.Integration;

/// <summary>
/// <c>Tcms.Integration</c>'s source and meter (plan 029 §4). Metrics carry no id, and no webhook URL, token, credential or
/// account goes into any attribute or log message.
/// </summary>
internal static class IntegrationTelemetry
{
    private static readonly ModuleTelemetry Module = TcmsTelemetry.For("Integration");

    /// <summary>One exchange with a tracker, tagged with its provider and operation.</summary>
    public const string TrackerCallSpan = "integration.tracker.call";

    /// <summary>One issue filing, from the gate to the commit.</summary>
    public const string IssueCreateSpan = "integration.tracker.issue.create";

    /// <summary>One channel told of one occurrence.</summary>
    public const string NotificationDeliverSpan = "integration.notification.deliver";

    public const string ChannelKindTag = "channel_kind";

    public const string EventTypeTag = "event_type";

    public const string ProviderTag = "provider";

    public const string OperationTag = "operation";

    public const string OutcomeTag = "outcome";

    public static ActivitySource Source => Module.Source;

    /// <summary>Calls to a tracker by <c>provider</c> and <c>outcome</c> (<c>ok</c>, <c>unavailable</c>, <c>refused</c> by the guard).</summary>
    public static readonly Counter<long> TrackerCalls = Module.Meter.CreateCounter<long>(
        "tcms.integration.tracker.calls", "{call}", "Calls to an issue tracker.");

    /// <summary>Issue preview lookups answered from the cache (<c>hit</c>) or from the tracker (<c>miss</c>).</summary>
    public static readonly Counter<long> TrackerCacheLookups = Module.Meter.CreateCounter<long>(
        "tcms.integration.tracker.cache", "{lookup}", "Tracker issue cache lookups.");

    /// <summary>Outbound requests the destination guard refused, by <c>verdict</c>; a webhook's is posted anyway (D3).</summary>
    public static readonly Counter<long> OutboundRefused = Module.Meter.CreateCounter<long>(
        "tcms.integration.outbound.refused", "{request}", "Outbound requests the destination guard refused.");

    /// <summary>Delivery attempts by <c>channel_kind</c>, <c>event_type</c> and <c>outcome</c> (<c>sent</c>, <c>failed</c>).</summary>
    public static readonly Counter<long> NotificationDeliveries = Module.Meter.CreateCounter<long>(
        "tcms.integration.notification.deliveries", "{delivery}", "Notification delivery attempts.");
}

using System.Diagnostics;
using System.Diagnostics.Metrics;
using Tcms.Http.Telemetry;

namespace Tcms.Tracker;

/// <summary>
/// <c>Tcms.Tracker</c>'s source and meter (plan 030 §4). Spans carry the company, project and user ids; no title, description,
/// label or status name goes into any attribute.
/// </summary>
internal static class TrackerTelemetry
{
    private static readonly ModuleTelemetry Module = TcmsTelemetry.For("Tracker");

    /// <summary>One create, from the gate to the commit; tagged with its outcome.</summary>
    public const string IssueCreateSpan = "tracker.issue.create";

    /// <summary>One field edit, from the gate to the save; tagged with its outcome.</summary>
    public const string IssueUpdateSpan = "tracker.issue.update";

    public const string LevelTag = "level";

    public static ActivitySource Source => Module.Source;

    /// <summary>Issues filed, by <c>level</c> (<c>epic</c>, <c>story</c>, <c>task</c>). A replayed create files nothing and is not counted.</summary>
    public static readonly Counter<long> IssuesCreated = Module.Meter.CreateCounter<long>(
        "tcms.tracker.issues.created", "{issue}", "Issues created.");
}

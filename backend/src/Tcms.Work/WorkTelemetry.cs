using System.Diagnostics;
using System.Diagnostics.Metrics;
using Tcms.Http.Telemetry;

namespace Tcms.Work;

/// <summary>
/// <c>Tcms.Work</c>'s source and meter (plan 030 §4). Spans carry the company, project and user ids; no title, note or
/// source type goes into any attribute.
/// </summary>
internal static class WorkTelemetry
{
    private static readonly ModuleTelemetry Module = TcmsTelemetry.For("Work");

    /// <summary>One board asked for, from the gate to the assembled cards; tagged with which board and its outcome.</summary>
    public const string BoardReadSpan = "work.board.read";

    /// <summary>One annotation written.</summary>
    public const string AnnotationPutSpan = "work.annotation.put";

    /// <summary>What waits on one caller, read; tagged with how many items wait and its outcome.</summary>
    public const string HomeNeedsYouSpan = "work.home.needs_you";

    /// <summary>What is in progress and was done, read for one caller; tagged with how much was done and its outcome.</summary>
    public const string HomeActivitySpan = "work.home.activity";

    /// <summary>How many pieces of work were done in the period, those past the list's limit included.</summary>
    public const string DoneTag = "tcms.work.home.done";

    /// <summary>How many items wait, those past the list's limit included.</summary>
    public const string ItemsTag = "tcms.work.home.items";

    /// <summary><c>project</c>, <c>personal</c> or <c>team</c>.</summary>
    public const string BoardTag = "tcms.work.board";

    public static ActivitySource Source => Module.Source;

    /// <summary>How many cards one answered board held.</summary>
    public static readonly Histogram<long> BoardCards = Module.Meter.CreateHistogram<long>(
        "tcms.work.board.cards", "{card}", "Cards on one board read.");
}

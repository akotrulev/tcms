using System.Diagnostics;
using System.Diagnostics.Metrics;
using Tcms.Http.Telemetry;

namespace Tcms.Time;

/// <summary>
/// <c>Tcms.Time</c>'s source and meter (plan 032 §4). Spans carry the company, user and project ids and an outcome; no hour count or
/// note goes into any attribute, and no metric carries an id.
/// </summary>
internal static class TimeTelemetry
{
    private static readonly ModuleTelemetry Module = TcmsTelemetry.For("Time");

    /// <summary>One entry logged, from validation to the commit; tagged with its outcome.</summary>
    public const string EntryLogSpan = "time.entry.log";

    /// <summary>One decision asked for on a period, from the lookup to the commit; tagged with its outcome.</summary>
    public const string TimesheetDecideSpan = "time.timesheet.decide";

    public static ActivitySource Source => Module.Source;

    /// <summary>Entries logged, by <c>subject_type</c> (<c>issue</c>, <c>meeting</c>, <c>leave</c>, <c>training</c>, <c>internal</c>).</summary>
    public static readonly Counter<long> EntriesLogged = Module.Meter.CreateCounter<long>(
        "tcms.time.entries.logged", "{entry}", "Time entries logged.");

    /// <summary>Periods decided, by <c>decision</c> (<c>approved</c>, <c>rejected</c>).</summary>
    public static readonly Counter<long> TimesheetsDecided = Module.Meter.CreateCounter<long>(
        "tcms.time.timesheets.decided", "{timesheet}", "Timesheet periods approved or rejected.");
}

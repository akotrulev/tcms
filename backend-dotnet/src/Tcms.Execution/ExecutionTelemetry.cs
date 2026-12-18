using System.Diagnostics;
using System.Diagnostics.Metrics;
using Tcms.Http.Telemetry;

namespace Tcms.Execution;

/// <summary>
/// <c>Tcms.Execution</c>'s source (plan 028 §4). Spans carry the company, project and user ids; no name, key, title or body goes
/// into any attribute.
/// </summary>
internal static class ExecutionTelemetry
{
    private static readonly ModuleTelemetry Module = TcmsTelemetry.For("Execution");

    /// <summary>One plan create, from the gate to the commit; tagged with its outcome.</summary>
    public const string PlanCreateSpan = "execution.plan.create";

    /// <summary>One run create or clone, from the gate to the commit; tagged with its outcome.</summary>
    public const string RunCreateSpan = "execution.run.create";

    /// <summary>One run status move, from the gate to the save; tagged with its outcome.</summary>
    public const string RunStatusSpan = "execution.run.status";

    /// <summary>One verdict recorded or amended by hand, from the path's reading to the commit; tagged with its outcome.</summary>
    public const string ResultRecordSpan = "execution.result.record";

    /// <summary>One evidence upload, from the path's reading to the commit; tagged with its outcome. No file name, ever.</summary>
    public const string EvidenceAttachSpan = "execution.evidence.attach";

    /// <summary>One plan's statistics, tagged with the policy and whether a rollup or the executions answered.</summary>
    public const string PlanStatisticsSpan = "execution.plan.statistics";

    /// <summary>One posted report, from validation to the commit; tagged with its outcome.</summary>
    public const string IngestSpan = "execution.ingestion.ingest";

    /// <summary>One report parse, tagged with its format and whether it could be read.</summary>
    public const string ReportParseSpan = "execution.report.parse";

    /// <summary>One schedule's fire, from the re-read to the commit; tagged <c>fired</c>, <c>failed</c> or <c>skipped</c>.</summary>
    public const string ScheduleFireSpan = "execution.schedule.fire";

    public const string FormatTag = "format";

    public static ActivitySource Source => Module.Source;

    /// <summary>Runs created, by <c>source</c> (<c>manual</c>, <c>ingested</c>, <c>scheduled</c>).</summary>
    public static readonly Counter<long> RunsCreated = Module.Meter.CreateCounter<long>(
        "tcms.execution.runs.created", "{run}", "Test runs created.");

    /// <summary>Runs ended, by <c>status</c> (<c>completed</c>, <c>aborted</c>).</summary>
    public static readonly Counter<long> RunsClosed = Module.Meter.CreateCounter<long>(
        "tcms.execution.runs.closed", "{run}", "Test runs completed or aborted.");

    /// <summary>Verdicts recorded, amendments included, by <c>source</c> (<c>manual</c>, <c>ingested</c>).</summary>
    public static readonly Counter<long> ResultsRecorded = Module.Meter.CreateCounter<long>(
        "tcms.execution.results.recorded", "{result}", "Execution results recorded.");

    /// <summary>The size of each file attached to a result.</summary>
    public static readonly Histogram<long> EvidenceSize = Module.Meter.CreateHistogram<long>(
        "tcms.execution.evidence.size", "By", "Evidence files attached to results.");

    /// <summary>Ingestion jobs, by <c>format</c> and <c>outcome</c> (<c>completed</c>, <c>failed</c>, <c>replayed</c>).</summary>
    public static readonly Counter<long> IngestionJobs = Module.Meter.CreateCounter<long>(
        "tcms.execution.ingestion.jobs", "{job}", "CI reports ingested, refused as unreadable or replayed.");

    /// <summary>Tests of completed ingestions that recorded no result.</summary>
    public static readonly Counter<long> IngestionUnmatched = Module.Meter.CreateCounter<long>(
        "tcms.execution.ingestion.unmatched", "{test}", "Reported tests that no result was recorded for.");

    /// <summary>Due schedules fired, by <c>outcome</c>: <c>fired</c> with a run, <c>failed</c> without one.</summary>
    public static readonly Counter<long> SchedulesFired = Module.Meter.CreateCounter<long>(
        "tcms.execution.schedule.fired", "{run}", "Due run schedules fired.");
}

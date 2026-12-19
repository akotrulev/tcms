using System.Diagnostics;
using System.Diagnostics.Metrics;
using Tcms.Http.Telemetry;

namespace Tcms.Reporting;

/// <summary><c>Tcms.Reporting</c>'s source and meter (plan 031 §4). Spans carry the company id; metrics carry no id.</summary>
internal static class ReportingTelemetry
{
    private static readonly ModuleTelemetry Module = TcmsTelemetry.For("Reporting");

    /// <summary>One company's fact-log refresh, the two signals read off it included.</summary>
    public const string FactsRefreshSpan = "reporting.facts.refresh";

    /// <summary>One company's refresh of both rollups.</summary>
    public const string RollupsRefreshSpan = "reporting.rollups.refresh";

    /// <summary>One report's computation.</summary>
    public const string ComputeSpan = "reporting.compute";

    /// <summary>One document rendered in one format.</summary>
    public const string RenderSpan = "reporting.render";

    /// <summary>One release's burn-up.</summary>
    public const string BurnUpSpan = "reporting.analytics.burn_up";

    /// <summary>One project's cycle-time bands.</summary>
    public const string CycleTimeSpan = "reporting.analytics.cycle_time";

    /// <summary>One project's cumulative flow.</summary>
    public const string FlowSpan = "reporting.analytics.flow";

    /// <summary>Accepting one report request.</summary>
    public const string JobRequestSpan = "reporting.job.request";

    /// <summary>One claimed job: computed, rendered, stored and recorded.</summary>
    public const string JobRunSpan = "reporting.job.run";

    public const string TableTag = "table";

    public const string ReportTypeTag = "report_type";

    public const string FormatTag = "format";

    public static ActivitySource Source => Module.Source;

    /// <summary>Fact rows inserted or corrected.</summary>
    public static readonly Counter<long> FactsProjected = Module.Meter.CreateCounter<long>(
        "tcms.reporting.facts.projected", "{fact}", "Execution facts inserted or corrected.");

    /// <summary>Rollup rows inserted, corrected or pruned, by <c>table</c> (<c>suite_run_summary</c>, <c>plan_snapshot</c>).</summary>
    public static readonly Counter<long> RollupRowsWritten = Module.Meter.CreateCounter<long>(
        "tcms.reporting.rollups.written", "{row}", "Rollup rows inserted, corrected or pruned.");

    /// <summary>How long a report's model took to compute, by <c>report_type</c>; computed reports only.</summary>
    public static readonly Histogram<double> ComputeDuration = Module.Meter.CreateHistogram<double>(
        "tcms.reporting.compute.duration", "s", "Time to compute a report's model.");

    /// <summary>Jobs by <c>outcome</c>: <c>accepted</c>, <c>replayed</c>, <c>completed</c>, <c>failed</c>, <c>abandoned</c>.</summary>
    public static readonly Counter<long> Jobs = Module.Meter.CreateCounter<long>(
        "tcms.reporting.jobs", "{job}", "Report jobs by what became of them.");

    /// <summary>The size of each stored artifact, by <c>format</c> (<c>md</c>, <c>html</c>, <c>json</c>).</summary>
    public static readonly Histogram<long> ArtifactSize = Module.Meter.CreateHistogram<long>(
        "tcms.reporting.artifact.size", "By", "Size of a stored report artifact.");
}

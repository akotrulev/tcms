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

    public const string TableTag = "table";

    public static ActivitySource Source => Module.Source;

    /// <summary>Fact rows inserted or corrected.</summary>
    public static readonly Counter<long> FactsProjected = Module.Meter.CreateCounter<long>(
        "tcms.reporting.facts.projected", "{fact}", "Execution facts inserted or corrected.");

    /// <summary>Rollup rows inserted, corrected or pruned, by <c>table</c> (<c>suite_run_summary</c>, <c>plan_snapshot</c>).</summary>
    public static readonly Counter<long> RollupRowsWritten = Module.Meter.CreateCounter<long>(
        "tcms.reporting.rollups.written", "{row}", "Rollup rows inserted, corrected or pruned.");
}

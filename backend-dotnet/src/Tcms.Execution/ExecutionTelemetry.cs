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
}

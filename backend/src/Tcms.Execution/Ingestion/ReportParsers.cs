using System.Diagnostics;
using Tcms.Execution.Executions;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;

namespace Tcms.Execution.Ingestion;

/// <summary>The parser of each dialect — the Java <c>ReportParsers</c>.</summary>
internal sealed class ReportParsers
{
    private readonly Dictionary<ReportFormat, IReportParser> byFormat;

    /// <exception cref="InvalidOperationException">A format has no parser: a wiring fault, never a malformed report.</exception>
    public ReportParsers(IEnumerable<IReportParser> parsers)
    {
        byFormat = parsers.ToDictionary(parser => parser.Format);
        if (Enum.GetValues<ReportFormat>().Except(byFormat.Keys).ToList() is { Count: > 0 } missing)
        {
            throw new InvalidOperationException($"No report parser for {string.Join(", ", missing)}.");
        }
    }

    /// <summary>
    /// The report's tests in the named dialect. A duration outside what a result may hold is unknown: the response member is
    /// 32-bit, so a longer one would make its run unreadable (plan 028 D27).
    /// </summary>
    /// <exception cref="MalformedReportException">The payload is not that dialect.</exception>
    public IReadOnlyList<IngestedResult> Parse(ReportFormat format, string report)
    {
        using var activity = ExecutionTelemetry.Source.StartActivity(ExecutionTelemetry.ReportParseSpan);
        activity?.SetTag(ExecutionTelemetry.FormatTag, format.ToString());
        try
        {
            IReadOnlyList<IngestedResult> results =
            [
                .. byFormat[format].Parse(report).Select(result =>
                    result.DurationMs is < 0 or > ResultRules.MaxDurationMs ? result with { DurationMs = null } : result),
            ];
            activity?.SetTag(TelemetryAttributes.Outcome, "parsed");
            return results;
        }
        catch (MalformedReportException)
        {
            activity?.SetTag(TelemetryAttributes.Outcome, "malformed");
            throw;
        }
    }
}

using Tcms.Http.Contract;

namespace Tcms.Reporting;

/// <summary>The <c>aggregate_execution</c> report: the Java <c>AggregateExecutionReport</c>. Plan 031 B3 implements it.</summary>
public interface IAggregateExecutionReport : IReportComputation
{
    /// <summary>
    /// Every status kind by severity, worst first (the Java <c>WORST_FIRST</c>): a kind left out would rank as the best
    /// result a case has.
    /// </summary>
    IReadOnlyList<StatusKind> WorstFirst { get; }
}

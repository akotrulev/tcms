using Tcms.Http.Contract;

namespace Tcms.Execution.Ingestion;

/// <summary>One report dialect — the Java <c>ReportParser</c>. One implementation per <see cref="ReportFormat"/>.</summary>
internal interface IReportParser
{
    ReportFormat Format { get; }

    /// <summary>Every test the report names, in document order.</summary>
    /// <exception cref="MalformedReportException">The payload is not this dialect.</exception>
    IReadOnlyList<IngestedResult> Parse(string report);
}

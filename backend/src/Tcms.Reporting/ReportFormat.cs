namespace Tcms.Reporting;

/// <summary>
/// What a report's bytes are — the Java <c>ReportFormat</c>. The names are the ones <c>report_job.format</c> and
/// <c>report_artifact.format</c> store. It is what the schema may hold, not what this server renders: that is
/// <c>ReportRenderers</c>' answer, and <see cref="JSON"/> is written for every job beside the format asked for.
/// </summary>
public enum ReportFormat
{
    PDF,
    MD,
    HTML,
    CSV,
    XLSX,
    JSON,
}

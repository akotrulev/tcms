namespace Tcms.Execution.Ingestion;

/// <summary>
/// A report that could not be read, XML or JSON: the caller's mistake and remedy are the same. The message is served to the
/// caller and stored on the failed job, so it never quotes the report.
/// </summary>
internal sealed class MalformedReportException(string message, Exception? cause = null) : Exception(message, cause);

using System.Diagnostics;

namespace Tcms.Http.Telemetry;

public static class ActivityFailures
{
    /// <summary>
    /// Marks <paramref name="activity"/> failed by <paramref name="failure"/>: status <c>Error</c> described by the
    /// exception's type (never its message, which may quote data), and the exception as a span event.
    /// </summary>
    public static void Failed(this Activity? activity, Exception failure)
    {
        ArgumentNullException.ThrowIfNull(failure);
        activity?.SetStatus(ActivityStatusCode.Error, failure.GetType().Name);
        activity?.AddException(failure);
    }
}

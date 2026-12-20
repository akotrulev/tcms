namespace Tcms.Tracker.Imports;

/// <summary>
/// The Java <c>ImportSourceUnavailableException</c>: one state for every source-side failure, answered <c>502</c> with this
/// message.
/// </summary>
public sealed class ImportSourceUnavailableException : Exception
{
    public ImportSourceUnavailableException()
    {
    }

    public ImportSourceUnavailableException(string message)
        : base(message)
    {
    }

    public ImportSourceUnavailableException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

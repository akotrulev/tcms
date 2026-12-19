namespace Tcms.Integration.Tracker;

/// <summary>The tracker did not answer, or would not. Its message is shown to the person whose call it was, so it names no credential.</summary>
internal sealed class TrackerUnavailableException : Exception
{
    public TrackerUnavailableException()
    {
    }

    public TrackerUnavailableException(string message)
        : base(message)
    {
    }

    public TrackerUnavailableException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

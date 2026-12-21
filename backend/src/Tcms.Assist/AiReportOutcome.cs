namespace Tcms.Assist;

/// <summary>What became of a result report.</summary>
internal enum AiReportOutcome
{
    Recorded,

    /// <summary>No live lease has that id.</summary>
    UnknownLease,

    /// <summary>The job was cancelled while it ran; its tokens are counted.</summary>
    Cancelled,
}

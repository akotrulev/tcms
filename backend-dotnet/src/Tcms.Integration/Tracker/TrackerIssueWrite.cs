namespace Tcms.Integration.Tracker;

/// <summary>What a filing answered — the Java <c>TrackerIssueService.Outcome</c>.</summary>
internal abstract record TrackerIssueWrite
{
    private TrackerIssueWrite()
    {
    }

    internal sealed record NotFound : TrackerIssueWrite;

    internal sealed record Forbidden : TrackerIssueWrite;

    internal sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : TrackerIssueWrite;

    internal sealed record NotConnected : TrackerIssueWrite;

    internal sealed record Unavailable(string Detail) : TrackerIssueWrite;

    internal sealed record Filed(TrackerIssueCreatedView View, bool Created) : TrackerIssueWrite;
}

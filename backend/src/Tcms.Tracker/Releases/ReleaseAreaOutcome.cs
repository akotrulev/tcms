using Tcms.Http.Contract;
using ReleaseAreaView = Tcms.Http.Contract.ReleaseArea;

namespace Tcms.Tracker.Releases;

/// <summary>What setting an area's owner and name, or moving an issue between parts, came to.</summary>
internal abstract record ReleaseAreaOutcome
{
    private ReleaseAreaOutcome()
    {
    }

    public sealed record Set(ReleaseAreaView View) : ReleaseAreaOutcome;

    public sealed record Moved(ReleaseContents Contents) : ReleaseAreaOutcome;

    public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : ReleaseAreaOutcome;

    /// <summary>The release is still open.</summary>
    public sealed record NotCut : ReleaseAreaOutcome;

    public sealed record Frozen(string Detail) : ReleaseAreaOutcome;

    /// <summary>A task listed under its story.</summary>
    public sealed record NotAReleaseIssue : ReleaseAreaOutcome;

    /// <summary>The release has no such issue, or is itself gone.</summary>
    public sealed record NotFound : ReleaseAreaOutcome;

    /// <summary>Another writer moved a row's <c>lock_version</c> first.</summary>
    public sealed record Stale : ReleaseAreaOutcome;
}

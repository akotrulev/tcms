using Tcms.Http.Contract;

namespace Tcms.Tracker.Releases;

/// <summary>What the preview or the cut of a release a caller may cut came to.</summary>
internal abstract record CutOutcome
{
    private CutOutcome()
    {
    }

    public sealed record Previewed(CutPreview View) : CutOutcome;

    public sealed record Done(CutResult Result) : CutOutcome;

    /// <param name="Release">The refusing release's stack and version, or null for a refusal that is not one release's.</param>
    public sealed record Refused(CutDecision Reason, string? Release) : CutOutcome;

    /// <summary>
    /// A named release is not one of the project's, or was deleted, with its stack's archive, before the cut could lock it.
    /// </summary>
    public sealed record Gone : CutOutcome;

    /// <summary>Another writer moved a row's <c>lock_version</c> first.</summary>
    public sealed record Stale : CutOutcome;
}

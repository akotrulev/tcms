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

    public sealed record Refused(CutDecision Reason) : CutOutcome;

    /// <summary>The release was deleted, with its stack's archive, before the cut could lock it.</summary>
    public sealed record Gone : CutOutcome;

    /// <summary>Another writer moved a row's <c>lock_version</c> first.</summary>
    public sealed record Stale : CutOutcome;
}

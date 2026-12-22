using Tcms.Http.Contract;

namespace Tcms.Tracker.Releases;

/// <summary>What a production mark, its undoing, a close, or a smoke test's write or list came to.</summary>
internal abstract record ReleaseStepOutcome
{
    private ReleaseStepOutcome()
    {
    }

    /// <summary>The span's outcome.</summary>
    public string Name => GetType().Name.ToLowerInvariant();

    /// <summary>Every release that took the step, the one on the path first.</summary>
    public sealed record Stepped(ReleaseStepResult Result) : ReleaseStepOutcome;

    public sealed record Unmarked(ReleaseContents Contents) : ReleaseStepOutcome;

    public sealed record Recorded(SmokeTest View) : ReleaseStepOutcome;

    public sealed record Listed(IReadOnlyList<SmokeTest> SmokeTests) : ReleaseStepOutcome;

    public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : ReleaseStepOutcome;

    /// <summary>An API token asked for what only a signed-in person does.</summary>
    public sealed record PersonRequired : ReleaseStepOutcome;

    /// <param name="Release">The refusing release's stack and version, or null for a refusal that is not one release's.</param>
    public sealed record Refused(StepRefusal Reason, string? Release) : ReleaseStepOutcome;

    /// <summary>A named release is not one of the project's, or is gone.</summary>
    public sealed record NotFound : ReleaseStepOutcome;

    /// <summary>Another writer moved a row's <c>lock_version</c> first.</summary>
    public sealed record Stale : ReleaseStepOutcome;
}

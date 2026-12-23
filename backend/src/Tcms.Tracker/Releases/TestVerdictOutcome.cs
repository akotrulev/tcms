using Tcms.Http.Contract;

namespace Tcms.Tracker.Releases;

/// <summary>What recording, clearing or listing the verdicts of one issue came to.</summary>
internal abstract record TestVerdictOutcome
{
    private TestVerdictOutcome()
    {
    }

    /// <summary>The span's outcome.</summary>
    public string Name => GetType().Name.ToLowerInvariant();

    public sealed record Recorded(ReleaseIssue View) : TestVerdictOutcome;

    public sealed record Listed(IReadOnlyList<TestVerdict> Verdicts) : TestVerdictOutcome;

    public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : TestVerdictOutcome;

    /// <summary>An API token asked for what only a signed-in person records.</summary>
    public sealed record PersonRequired : TestVerdictOutcome;

    /// <summary>The release is still open.</summary>
    public sealed record NotCut : TestVerdictOutcome;

    /// <summary>The release is closed.</summary>
    public sealed record Frozen(string Detail) : TestVerdictOutcome;

    /// <summary>A task listed under its story, an epic, or an issue that is not in the release.</summary>
    public sealed record NotAReleaseIssue : TestVerdictOutcome;

    /// <summary>The <c>runId</c> sent is no run of this release that reports on the issue.</summary>
    public sealed record NotTheIssuesRun : TestVerdictOutcome;

    /// <summary>The current verdict is not the one the caller read.</summary>
    public sealed record CheckChanged : TestVerdictOutcome;

    /// <summary>The project has no such issue, or the release is gone.</summary>
    public sealed record NotFound : TestVerdictOutcome;

    /// <summary>Another write landed on the issue between the read and the save.</summary>
    public sealed record Stale : TestVerdictOutcome;
}

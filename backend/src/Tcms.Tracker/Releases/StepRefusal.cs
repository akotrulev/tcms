using Tcms.Http.Contract;

namespace Tcms.Tracker.Releases;

/// <summary>Why a step of a cut release, or its smoke test, was refused.</summary>
internal abstract record StepRefusal
{
    private StepRefusal()
    {
    }

    /// <summary>The release is still open.</summary>
    public sealed record NotCut : StepRefusal;

    /// <summary>The release is closed.</summary>
    public sealed record Frozen(string Version) : StepRefusal;

    public sealed record AlreadyInProduction : StepRefusal;

    public sealed record NotInProduction : StepRefusal;

    /// <summary>No smoke test since the production mark, or the current one failed.</summary>
    public sealed record SmokeNotPassed : StepRefusal;

    public sealed record MustTestUnpassed(IReadOnlyList<string> Keys) : StepRefusal;

    /// <summary>The issues that have not passed are no longer the ones the caller was shown.</summary>
    public sealed record Changed : StepRefusal;

    /// <summary>Needs the step would go without that the caller has not acknowledged.</summary>
    public sealed record NeedsUnmet(IReadOnlyList<NeedPair> Pairs) : StepRefusal;

    /// <summary>The current smoke test is not the one the caller read.</summary>
    public sealed record CheckChanged : StepRefusal;
}

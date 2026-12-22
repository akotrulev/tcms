using Tcms.Http.Contract;

namespace Tcms.Tracker.Releases.Packs;

/// <summary>What reading or writing a part's sheet came to.</summary>
internal abstract record PackOutcome
{
    private PackOutcome()
    {
    }

    /// <summary>The span's outcome.</summary>
    public string Name => GetType().Name.ToLowerInvariant();

    public sealed record Read(ReleasePack Pack) : PackOutcome;

    public sealed record Material(PackMaterial Issues) : PackOutcome;

    public sealed record Saved(PackIssue Issue) : PackOutcome;

    public sealed record Prompt(PackPrompt Built) : PackOutcome;

    /// <summary>Writing was asked for.</summary>
    public sealed record Asked(PackWriteResult Result) : PackOutcome;

    public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : PackOutcome;

    /// <summary>An API token asked for what only a signed-in person sets.</summary>
    public sealed record PersonRequired : PackOutcome;

    /// <summary>The release is still open.</summary>
    public sealed record NotCut : PackOutcome;

    /// <summary>The release is closed.</summary>
    public sealed record Frozen(string Detail) : PackOutcome;

    /// <summary>A task listed under its story, an epic, or an issue that is not in the release.</summary>
    public sealed record NotAReleaseIssue : PackOutcome;

    /// <summary>A person holds the entry and no redraft was asked for.</summary>
    public sealed record EntryHeld : PackOutcome;

    /// <summary>The entry was written since the caller read it.</summary>
    public sealed record EntryChanged : PackOutcome;

    /// <summary>No such part, or no such issue in the project.</summary>
    public sealed record NotFound : PackOutcome;
}

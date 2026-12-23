namespace Tcms.Tracker.Releases.Packs;

/// <summary>What a save of a sheet entry comes to under the writer table (plan 044 §2).</summary>
internal enum EntryDecision
{
    /// <summary>A signed-in person's save: stored, and held from now on.</summary>
    SaveHeld,

    /// <summary>An API token's save: stored, and nobody holds it.</summary>
    SaveDrafted,

    /// <summary>A token over an entry a person holds, with no redraft asked for.</summary>
    Held,

    /// <summary>The entry is not the one the caller read.</summary>
    Changed,
}

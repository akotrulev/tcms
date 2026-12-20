namespace Tcms.Tracker.Releases;

/// <summary>What an import's released versions became: the stack they went into and each one's release (plan 036 §2).</summary>
/// <param name="ReleaseIds">By the importer's own key for the source's version name.</param>
internal sealed record ImportedReleases(Guid? StackId, IReadOnlyDictionary<string, Guid> ReleaseIds)
{
    public static ImportedReleases None { get; } = new(null, new Dictionary<string, Guid>());
}

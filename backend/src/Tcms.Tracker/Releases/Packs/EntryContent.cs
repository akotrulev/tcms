using Tcms.Http.Contract;

namespace Tcms.Tracker.Releases.Packs;

/// <summary>A sheet entry ready to be stored: trimmed, within its limits.</summary>
/// <param name="MaterialVersion">What the writer says it was written from; null means the material as it is at the save.</param>
/// <param name="LockVersion">The version of the entry the writer read, or null.</param>
internal sealed record EntryContent(
    string Body, IReadOnlyList<PackQuestion> Questions, bool EvidenceOnly, string? MaterialVersion, long? LockVersion);

namespace Tcms.Tracker.Releases.Packs;

/// <summary><c>PackEntryInput</c> as bound: every member nullable, so a missing one is a field error and not a default.</summary>
internal sealed record PackEntryBody(
    string? Body, IReadOnlyList<PackQuestionBody?>? Questions, bool? EvidenceOnly, bool? NoScreen, string? MaterialVersion, long? LockVersion);

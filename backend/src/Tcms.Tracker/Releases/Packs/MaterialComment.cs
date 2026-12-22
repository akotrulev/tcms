namespace Tcms.Tracker.Releases.Packs;

/// <summary>A comment as the material version sees it: which one, and when it was last edited.</summary>
internal sealed record MaterialComment(Guid Id, DateTime? EditedAt);

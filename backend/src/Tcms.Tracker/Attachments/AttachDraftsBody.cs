namespace Tcms.Tracker.Attachments;

/// <summary>The contract's <c>AttachDraftsInput</c> as sent: an absent <c>draftIds</c> is told from an empty one.</summary>
internal sealed record AttachDraftsBody(IReadOnlyList<Guid>? DraftIds);

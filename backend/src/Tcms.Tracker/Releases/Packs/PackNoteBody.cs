namespace Tcms.Tracker.Releases.Packs;

/// <summary><c>PackNoteInput</c> as bound: a missing <c>part</c> is a field error and not part 0.</summary>
internal sealed record PackNoteBody(Guid? AreaId, int? Part, string? Note);

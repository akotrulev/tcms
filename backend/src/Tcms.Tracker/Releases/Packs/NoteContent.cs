namespace Tcms.Tracker.Releases.Packs;

/// <summary>A tester note ready to be stored; a null <paramref name="Note"/> clears it.</summary>
internal sealed record NoteContent(Guid? AreaId, int Part, string? Note);

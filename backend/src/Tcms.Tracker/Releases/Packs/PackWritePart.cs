namespace Tcms.Tracker.Releases.Packs;

/// <summary>One part of a release area as the writing events name it; a null area is "No area". The member names are a wire format.</summary>
internal sealed record PackWritePart(Guid? AreaId, int Part);

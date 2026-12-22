namespace Tcms.Tracker.Releases.Packs;

/// <summary>This module's reading of <c>tracker.pack_write_cancelled</c>, which it raises. The member name is a wire format.</summary>
internal sealed record PackWriteCancelled(Guid ReleaseId);

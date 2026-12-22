namespace Tcms.Tracker.Releases;

/// <summary>
/// <c>ReleaseAreaInput</c> as bound: every member nullable, so a missing part is a field error and not part 0.
/// <c>started</c> alone may be absent: it starts testing when true and changes nothing otherwise.
/// </summary>
internal sealed record ReleaseAreaBody(Guid? AreaId, int? Part, Guid? OwnerId, string? Name, bool? Started = null);

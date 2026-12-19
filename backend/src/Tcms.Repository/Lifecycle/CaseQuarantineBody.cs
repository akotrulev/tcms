namespace Tcms.Repository.Lifecycle;

/// <summary>
/// <c>quarantined</c> is nullable so an absent field arrives as null and is refused, rather than as a silent <c>false</c> that would release a
/// quarantine the caller never mentioned.
/// </summary>
internal sealed record CaseQuarantineBody(bool? Quarantined, string? Reason);

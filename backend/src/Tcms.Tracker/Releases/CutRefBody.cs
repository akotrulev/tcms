namespace Tcms.Tracker.Releases;

/// <summary><c>CutRef</c> as bound, one entry of <c>also</c>: nullable and with a day for the reasons of <see cref="CutBody"/>.</summary>
internal sealed record CutRefBody(
    Guid? ReleaseId,
    IReadOnlyList<string>? SeenKeys,
    IReadOnlyList<string>? HoldBack,
    string? NextVersion,
    DateOnly? NextTargetDate);

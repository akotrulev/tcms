using Tcms.Http.Contract;

namespace Tcms.Tracker.Releases;

/// <summary>
/// <c>CutInput</c> as bound: every member nullable, so a missing list is a field error and not an empty one, and the date a day, so
/// an unreadable one is a <c>400</c>. A null <paramref name="NextVersion"/> takes the proposed one. <paramref name="Also"/> names
/// further releases cut with the one on the path (plan 042).
/// </summary>
internal sealed record CutBody(
    IReadOnlyList<string>? SeenKeys,
    IReadOnlyList<string>? HoldBack,
    string? NextVersion,
    DateOnly? NextTargetDate,
    IReadOnlyList<CutRefBody?>? Also = null,
    IReadOnlyList<NeedPair?>? AcknowledgedNeeds = null);

using Tcms.Http.Contract;

namespace Tcms.Tracker.Releases;

/// <summary>
/// <c>ReleaseStepInput</c> as bound: every member nullable, so a missing list is a field error and not an empty one.
/// <paramref name="Also"/> names further releases taking the same step.
/// </summary>
internal sealed record ReleaseStepBody(
    IReadOnlyList<string>? UnpassedKeys,
    IReadOnlyList<NeedPair?>? AcknowledgedNeeds = null,
    IReadOnlyList<ReleaseStepRefBody?>? Also = null);

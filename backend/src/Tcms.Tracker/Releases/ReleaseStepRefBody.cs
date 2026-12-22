namespace Tcms.Tracker.Releases;

/// <summary>One entry of <c>ReleaseStepInput.also</c> as bound.</summary>
internal sealed record ReleaseStepRefBody(Guid? ReleaseId, IReadOnlyList<string>? UnpassedKeys);

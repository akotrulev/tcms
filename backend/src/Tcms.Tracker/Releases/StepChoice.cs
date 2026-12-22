namespace Tcms.Tracker.Releases;

/// <summary>One release a step takes, with the keys the caller was shown as not passed.</summary>
internal sealed record StepChoice(Guid ReleaseId, IReadOnlyList<string> UnpassedKeys);

namespace Tcms.Tracker.Releases.Runs;

/// <summary>A start ready to be stored.</summary>
internal sealed record RunStartContent(Guid? AreaId, int Part, string Build, string Environment, string? Assistant);

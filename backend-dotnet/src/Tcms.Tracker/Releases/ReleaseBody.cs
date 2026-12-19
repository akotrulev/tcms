namespace Tcms.Tracker.Releases;

/// <summary>
/// <c>ReleaseInput</c> and <c>ReleaseUpdate</c> as bound: every member nullable, and the date a day, so an unreadable one is a
/// <c>400</c>.
/// </summary>
internal sealed record ReleaseBody(string? Version, string? Description, DateOnly? TargetDate);

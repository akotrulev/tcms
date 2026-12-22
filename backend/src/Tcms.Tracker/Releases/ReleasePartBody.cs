namespace Tcms.Tracker.Releases;

/// <summary><c>ReleasePartInput</c> as bound, so a missing part is a field error and not part 0.</summary>
internal sealed record ReleasePartBody(int? Part);

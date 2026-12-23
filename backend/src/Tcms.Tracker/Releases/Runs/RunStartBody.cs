namespace Tcms.Tracker.Releases.Runs;

/// <summary><c>RunStart</c> as bound: <c>part</c> nullable, so a missing one is a field error and not part 0.</summary>
internal sealed record RunStartBody(Guid? AreaId, int? Part, string? Build, string? Environment, string? Assistant);

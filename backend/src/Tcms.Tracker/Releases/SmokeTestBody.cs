using Tcms.Http.Contract;

namespace Tcms.Tracker.Releases;

/// <summary><c>SmokeTestInput</c> as bound: <c>result</c> nullable, so a missing one is a field error and not a pass.</summary>
internal sealed record SmokeTestBody(SmokeTestInputResult? Result, string? Note, Guid? Replaces);

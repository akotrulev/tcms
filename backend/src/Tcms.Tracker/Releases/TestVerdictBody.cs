using Tcms.Http.Contract;

namespace Tcms.Tracker.Releases;

/// <summary><c>TestVerdictInput</c> as bound: <c>result</c> nullable, so a missing one is a field error and not a pass.</summary>
internal sealed record TestVerdictBody(TestVerdictInputResult? Result, CheckedSurface? Checked, string? Note, Guid? Replaces, Guid? RunId);

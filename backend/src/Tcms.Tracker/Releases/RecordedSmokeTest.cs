using Tcms.Http.Contract;

namespace Tcms.Tracker.Releases;

/// <summary>A smoke test ready to be added.</summary>
internal sealed record RecordedSmokeTest(SmokeTestResult Result, string? Note);

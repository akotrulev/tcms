using Tcms.Http.Contract;

namespace Tcms.Tracker.Boards;

/// <summary>An issue's newest verdict as its card reads it: the result, and the release it was recorded in.</summary>
internal sealed record CardVerdict(TestVerdictResult Result, FailedIn Release);

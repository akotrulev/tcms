using Tcms.Http.Contract;

namespace Tcms.Tracker.Releases.Runs;

/// <summary><c>RunFinish</c> as bound: every member nullable, so a missing one is a field error.</summary>
internal sealed record RunFinishBody(
    IReadOnlyList<RunFinishIssueBody?>? Issues,
    IReadOnlyList<RunFinishAssumptionBody?>? Assumptions,
    IReadOnlyList<RunDeviationBody?>? Deviations,
    string? LeftBehind);

internal sealed record RunFinishIssueBody(string? Key, RunIssueResult? Result, string? Note);

internal sealed record RunFinishAssumptionBody(string? IssueKey, string? Question, string? Assumed, string? Answer);

internal sealed record RunDeviationBody(string? What, string? Why);

/// <summary><c>RunAssumptionInput</c> as bound.</summary>
internal sealed record RunAssumptionBody(string? Correction);

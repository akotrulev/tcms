namespace Tcms.Execution.Runs;

/// <summary>
/// A run create's body as the caller sent it — the Java <c>RunWriteRequest</c>. Every member nullable, so that a missing one is
/// a field error and not a bind failure.
/// </summary>
internal sealed record RunWriteBody(
    string? Name,
    Guid? PlanId,
    Guid? ConfigurationId,
    string? ReleaseVersion,
    string? BuildNumber,
    string? CommitSha,
    string? Branch,
    IReadOnlyList<Guid?>? CaseIds,
    IReadOnlyList<Guid?>? SuiteIds,
    IReadOnlyList<string?>? Tags,
    Guid? AssigneeId,
    bool? OverrideApprovalGate);

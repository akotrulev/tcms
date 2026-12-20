namespace Tcms.Execution.Runs;

/// <summary>
/// The Java <c>RunCloneRequest</c>. An omitted configuration, release or build is the source's; the assignee and the gate
/// override are never inherited. <paramref name="Rescope"/> re-asks the source's recorded scope instead of copying its cases.
/// </summary>
internal sealed record RunCloneBody(
    string? Name,
    Guid? ConfigurationId,
    string? ReleaseVersion,
    string? BuildNumber,
    Guid? AssigneeId,
    bool? OverrideApprovalGate,
    bool? Rescope);

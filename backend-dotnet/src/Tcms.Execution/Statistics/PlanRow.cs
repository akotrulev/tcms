using Tcms.Http.Contract;

namespace Tcms.Execution.Statistics;

/// <summary>
/// One execution's part in a plan, whichever source built it: the live rows resolve the kind through the project's statuses, the
/// rollup rows carry the kind the refresh resolved. A rollup row is keyed by case, so it names no run.
/// </summary>
internal sealed record PlanRow(
    Guid ExecutionId,
    Guid CaseId,
    StatusKind Kind,
    DateTimeOffset? ExecutedAt,
    Guid? RunId,
    string? RunKey,
    Guid ConfigurationId,
    DateTimeOffset? RunStartedAt);

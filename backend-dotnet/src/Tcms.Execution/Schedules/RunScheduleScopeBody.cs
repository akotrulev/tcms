namespace Tcms.Execution.Schedules;

/// <summary>The four arms a schedule's <c>scope</c> may name, as sent.</summary>
internal sealed record RunScheduleScopeBody(
    Guid? PlanId,
    IReadOnlyList<Guid?>? CaseIds,
    IReadOnlyList<Guid?>? SuiteIds,
    IReadOnlyList<string?>? Tags);

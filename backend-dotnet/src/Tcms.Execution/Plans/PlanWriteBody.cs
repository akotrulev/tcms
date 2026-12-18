namespace Tcms.Execution.Plans;

/// <summary>
/// A plan create's body as the caller sent it — the Java <c>PlanWriteRequest</c>. Every member nullable and the criterion's
/// metric and operator strings, so a wrong value is a field error and not a bind failure.
/// </summary>
internal sealed record PlanWriteBody(
    string? Name,
    string? Description,
    string? MilestoneName,
    DateOnly? MilestoneDate,
    IReadOnlyList<Guid?>? SuiteIds,
    IReadOnlyList<Guid?>? CaseIds,
    IReadOnlyList<string?>? Tags,
    IReadOnlyList<PlanSectionBody?>? Sections,
    string? ScopeText,
    string? OutOfScopeText,
    IReadOnlyList<CriterionBody?>? EntryCriteria,
    IReadOnlyList<CriterionBody?>? ExitCriteria);

/// <summary>One section as sent — the Java <c>PlanSectionInput</c>.</summary>
internal sealed record PlanSectionBody(
    string? Name, IReadOnlyList<Guid?>? CaseIds, IReadOnlyList<Guid?>? SuiteIds, IReadOnlyList<string?>? Tags);

/// <summary>One entry or exit criterion — the Java <c>CriterionInput</c>, and the shape the column stores.</summary>
internal sealed record CriterionBody(string? Metric, string? Op, double? Value, string? Label);

namespace Tcms.Repository.Suites;

/// <summary>
/// <c>POST</c> and <c>PATCH</c> on a suite, read with every member nullable: the contract's <c>SuiteInput.name</c> is
/// non-nullable, so <c>{}</c> would bind as an empty name rather than "absent". An absent <c>tagRules</c>, <c>caseIds</c>,
/// <c>preconditions</c> or <c>postconditions</c> leaves the stored ones alone; an empty one clears them.
/// </summary>
internal sealed record SuiteBody(
    string? Name,
    string? Description,
    IReadOnlyList<string?>? TagRules,
    IReadOnlyList<Guid?>? CaseIds,
    IReadOnlyList<ConditionRefBody?>? Preconditions,
    IReadOnlyList<ConditionRefBody?>? Postconditions);

/// <summary>One condition a suite attaches: a library id, or an inline body the server refuses.</summary>
internal sealed record ConditionRefBody(Guid? ConditionId, IReadOnlyList<string>? InlineBody);

/// <summary><c>PUT …/status</c>'s body: the status as the caller spelled it, so an unknown one is a field error and not a bind failure.</summary>
internal sealed record SuiteStatusBody(string? Status);

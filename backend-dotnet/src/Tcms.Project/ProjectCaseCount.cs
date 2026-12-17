namespace Tcms.Project;

/// <summary>One project's live cases, from the grouped count; aliased to these names.</summary>
internal sealed record ProjectCaseCount(Guid ProjectId, long CaseCount);

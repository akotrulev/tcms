namespace Tcms.Execution.Mappings;

/// <summary>A confirmation as the caller sent it, every member nullable so a missing one is a field error.</summary>
internal sealed record AutomationMappingBody(string? TestName, Guid? CaseId);

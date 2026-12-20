namespace Tcms.Execution.Ingestion;

/// <summary>One parsed result and where it landed. <paramref name="CaseId"/> is null exactly when unmatched.</summary>
internal sealed record CaseMatch(IngestedResult Result, string Kind, Guid? CaseId);

namespace Tcms.Billing;

/// <summary>One project's approved hours.</summary>
internal sealed record ProjectHours(Guid ProjectId, decimal Hours);

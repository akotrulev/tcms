namespace Tcms.Billing;

/// <summary>One person's hours in a window whose period is not approved.</summary>
internal sealed record PersonHours(Guid PersonId, decimal Hours);

namespace Tcms.Staffing;

/// <summary>One person's approved hours in a window.</summary>
internal sealed record ApprovedHours(Guid PersonId, decimal Hours);

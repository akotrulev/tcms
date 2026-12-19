namespace Tcms.Staffing;

/// <summary>
/// <c>PersonProfileInput</c> with every member nullable, so that an absent one is told from a zero and answered under its own field.
/// </summary>
public sealed record PersonProfileBody(double? WeeklyHours, string? JobTitle, string? Location, DateOnly? ExperienceSince);

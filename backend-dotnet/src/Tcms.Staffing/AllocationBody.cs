namespace Tcms.Staffing;

/// <summary><c>AllocationInput</c> with every member nullable, so that an absent one is answered under its own field.</summary>
internal sealed record AllocationBody(Guid? PersonId, int? Percent, DateOnly? StartsOn, DateOnly? EndsOn, string? Note);

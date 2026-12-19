namespace Tcms.Staffing;

/// <summary><c>AllocationPatch</c>. Which members were sent is <see cref="Tcms.Http.PatchBody"/>'s to say.</summary>
internal sealed record AllocationPatchBody(int? Percent, DateOnly? StartsOn, DateOnly? EndsOn, string? Note);

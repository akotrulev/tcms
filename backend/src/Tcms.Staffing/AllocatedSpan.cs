namespace Tcms.Staffing;

/// <summary>A share of one person booked over a range, both days included.</summary>
internal sealed record AllocatedSpan(DateOnly StartsOn, DateOnly EndsOn, int Percent);

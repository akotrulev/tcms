namespace Tcms.Staffing;

/// <summary>A share of each day one person is away, both days included.</summary>
internal sealed record AbsentSpan(DateOnly StartsOn, DateOnly EndsOn, decimal Fraction);

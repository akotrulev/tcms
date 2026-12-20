namespace Tcms.Time;

/// <summary>One half-month, derived rather than stored — see <see cref="Periods"/>.</summary>
internal sealed record PeriodBounds(DateOnly StartsOn, DateOnly EndsOn);

namespace Tcms.Staffing;

/// <summary>One person over one window: what <see cref="Capacity"/> answers.</summary>
/// <param name="CapacityHours">Net of absence, at two places.</param>
/// <param name="AbsenceHours">What absence took, at two places.</param>
/// <param name="AllocatedPercent">The mean over the working days, truncated.</param>
/// <param name="AllocatedCapacityHours">The allocated share of the hours that survive absence, at two places.</param>
/// <param name="PeakPercent">The highest total on a day with capacity.</param>
/// <param name="FreeFrom">The first working day under 100%, or null when there is none.</param>
internal sealed record CapacityWindow(
    decimal CapacityHours,
    decimal AbsenceHours,
    int AllocatedPercent,
    decimal AllocatedCapacityHours,
    int PeakPercent,
    DateOnly? PeakOn,
    bool OverAllocated,
    DateOnly? FreeFrom);

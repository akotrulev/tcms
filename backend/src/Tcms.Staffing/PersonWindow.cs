using AbsenceRow = Tcms.Staffing.Persistence.Absence;
using AllocationRow = Tcms.Staffing.Persistence.Allocation;
using ProfileRow = Tcms.Staffing.Persistence.PersonProfile;

namespace Tcms.Staffing;

/// <summary>One person's rows over a window and the arithmetic over them.</summary>
/// <param name="Profile">Null when nobody has recorded their hours; the window's hours are then of a nominal week, never shown.</param>
internal sealed record PersonWindow(
    ProfileRow? Profile,
    CapacityWindow Window,
    IReadOnlyList<AllocationRow> Allocations,
    IReadOnlyList<AbsenceRow> Absences);

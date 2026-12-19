using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy.Persistence;
using AbsenceRow = Tcms.Staffing.Persistence.Absence;
using AllocationRow = Tcms.Staffing.Persistence.Allocation;
using ProfileRow = Tcms.Staffing.Persistence.PersonProfile;

namespace Tcms.Staffing;

/// <summary>
/// Loads what <see cref="Capacity"/> needs for a set of people in three reads — the Java <c>CapacityReader</c>. Every surface that
/// shows capacity comes here, so an absence zeroes it on all of them or none. Ungated: deciding whose capacity may be asked about
/// is the caller's.
/// </summary>
internal sealed class CapacityReader(TcmsDbContext db)
{
    public async Task<IReadOnlyDictionary<Guid, PersonWindow>> WindowsForAsync(
        IReadOnlyCollection<Guid> personIds, StaffingWindow window, CancellationToken cancellationToken)
    {
        if (personIds.Count == 0)
        {
            return new Dictionary<Guid, PersonWindow>();
        }

        Guid[] ids = [.. personIds];
        var profiles = await db.Set<ProfileRow>().AsNoTracking()
            .Where(profile => ids.Contains(profile.UserId))
            .ToDictionaryAsync(profile => profile.UserId, cancellationToken);
        var allocations = (await db.Set<AllocationRow>().AsNoTracking()
                .Where(row => ids.Contains(row.PersonId) && row.StartsOn <= window.To && row.EndsOn >= window.From)
                .OrderBy(row => row.StartsOn).ThenBy(row => row.Id)
                .ToListAsync(cancellationToken))
            .ToLookup(row => row.PersonId);
        var absences = (await db.Set<AbsenceRow>().AsNoTracking()
                .Where(row => ids.Contains(row.PersonId) && row.StartsOn <= window.To && row.EndsOn >= window.From)
                .OrderBy(row => row.StartsOn).ThenBy(row => row.Id)
                .ToListAsync(cancellationToken))
            .ToLookup(row => row.PersonId);
        return ids.ToDictionary(id => id, id => Of(profiles.GetValueOrDefault(id), [.. allocations[id]], [.. absences[id]], window));
    }

    public static AllocatedSpan SpanOf(AllocationRow row) => new(row.StartsOn, row.EndsOn, row.Percent);

    private static PersonWindow Of(
        ProfileRow? profile,
        IReadOnlyList<AllocationRow> allocations,
        IReadOnlyList<AbsenceRow> absences,
        StaffingWindow window) =>
        new(
            profile,
            Capacity.Of(
                profile?.WeeklyHours ?? Capacity.NominalWeek,
                window.From,
                window.To,
                [.. allocations.Select(SpanOf)],
                [.. absences.Select(row => new AbsentSpan(row.StartsOn, row.EndsOn, row.DayFraction))]),
            allocations,
            absences);
}

using Tcms.Http;

namespace Tcms.Staffing;

/// <summary>
/// The one function every capacity figure comes from — the Java <c>Capacity</c> (plan 032 D5). A pure function of the weekly hours,
/// two lists and a range: Monday to Friday, a day worth a fifth of the week, absences taking their share off it, and the peak read
/// off single days so that two consecutive allocations are not summed (017 D-e).
/// </summary>
internal static class Capacity
{
    private const decimal WorkingDaysAWeek = 5m;
    private const decimal Hundred = 100m;
    private const int Full = 100;

    public static CapacityWindow Of(
        decimal weeklyHours,
        DateOnly from,
        DateOnly to,
        IReadOnlyList<AllocatedSpan> allocations,
        IReadOnlyList<AbsentSpan> absences)
    {
        var daily = TcmsDecimal.DivideHalfUp(weeklyHours, WorkingDaysAWeek, 4);
        var capacity = 0m;
        var lost = 0m;
        var allocatedCapacity = 0m;
        var percentDays = 0L;
        var workingDays = 0L;
        var peak = 0;
        DateOnly? peakOn = null;
        DateOnly? freeFrom = null;

        // Over day numbers, so that a window ending on the last representable day still ends.
        for (var number = from.DayNumber; number <= to.DayNumber; number++)
        {
            var day = DateOnly.FromDayNumber(number);
            if (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            {
                continue;
            }

            workingDays++;
            var absent = Math.Min(
                absences.Where(absence => day >= absence.StartsOn && day <= absence.EndsOn).Sum(absence => absence.Fraction), 1m);
            var dayCapacity = daily * Math.Max(1m - absent, 0m);
            capacity += dayCapacity;
            lost += daily - dayCapacity;
            var booked = allocations.Where(span => day >= span.StartsOn && day <= span.EndsOn).Sum(span => span.Percent);
            percentDays += booked;
            allocatedCapacity += TcmsDecimal.DivideHalfUp(dayCapacity * booked, Hundred, 4);
            if (dayCapacity > 0 && booked > peak)
            {
                peak = booked;
                peakOn = day;
            }

            if (booked < Full)
            {
                freeFrom ??= day;
            }
        }

        return new CapacityWindow(
            TcmsDecimal.HalfUp(capacity, 2),
            TcmsDecimal.HalfUp(lost, 2),
            workingDays == 0 ? 0 : checked((int)(percentDays / workingDays)),
            TcmsDecimal.HalfUp(allocatedCapacity, 2),
            peak,
            peakOn,
            peak > Full,
            freeFrom);
    }

    /// <summary>
    /// The share <paramref name="spans"/> alone claim over the window, by the same mean a person's total is: neither contracted
    /// hours nor absences move a percentage, so the nominal week only keeps the two figures' rule one rule.
    /// </summary>
    public static int MeanPercentOf(IReadOnlyList<AllocatedSpan> spans, DateOnly from, DateOnly to) =>
        Of(NominalWeek, from, to, spans, []).AllocatedPercent;

    /// <summary>The week assumed for somebody with no profile, whose hours are then never shown.</summary>
    public const decimal NominalWeek = 40m;
}

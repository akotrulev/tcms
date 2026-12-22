using Tcms.Http.Contract;
using AbsenceRow = Tcms.Staffing.Persistence.Absence;
using AbsenceView = Tcms.Http.Contract.Absence;
using AllocationRow = Tcms.Staffing.Persistence.Allocation;
using AllocationView = Tcms.Http.Contract.Allocation;
using ProfileRow = Tcms.Staffing.Persistence.PersonProfile;
using ProfileView = Tcms.Http.Contract.PersonProfile;
using SkillView = Tcms.Http.Contract.Skill;

namespace Tcms.Staffing;

/// <summary>
/// Rows and figures as the generated contract types spell them. An hour figure with no profile is null, never zero, and so
/// are approved hours and utilisation while Time is switched off.
/// </summary>
internal static class StaffingViews
{
    private static readonly ProjectLabel Removed = new("—", "Removed project");

    public static ProfileView Profile(ProfileRow profile, DateOnly today) => new(
        profile.ExperienceSince is { } since ? Day(since) : null,
        profile.ExperienceSince is { } start ? WholeYears(start, today) : null,
        profile.JobTitle,
        profile.Location,
        profile.UserId,
        decimal.ToDouble(profile.WeeklyHours));

    public static AbsenceView Absence(AbsenceRow row) => new(
        decimal.ToDouble(row.DayFraction),
        Day(row.EndsOn),
        row.Id,
        Enum.Parse<AbsenceKind>(row.Kind),
        row.Note,
        row.PersonId,
        Day(row.StartsOn));

    public static AllocationView Allocation(AllocationRow row, UserRef person) => new(
        Day(row.EndsOn), row.Id, row.Note, row.Percent, person, row.PersonId, row.ProjectId, Day(row.StartsOn));

    public static PersonCapacity Person(
        UserRef person,
        PersonWindow held,
        IReadOnlyList<SkillView> skills,
        bool timeOn,
        decimal? approvedHours,
        IReadOnlyDictionary<Guid, ProjectLabel> projects,
        DateOnly today)
    {
        var window = held.Window;
        var profiled = held.Profile is not null;
        return new PersonCapacity(
            Hours(profiled, window.AbsenceHours),
            [.. held.Absences.Select(Absence)],
            Hours(profiled, window.AllocatedCapacityHours),
            window.AllocatedPercent,
            [.. held.Allocations.Select(row => Span(row, projects))],
            Hours(profiled && timeOn, approvedHours ?? 0m),
            Hours(profiled, window.CapacityHours),
            window.FreeFrom is { } free ? Day(free) : null,
            Math.Max(0, 100 - window.AllocatedPercent),
            window.OverAllocated,
            window.PeakOn is { } peak ? Day(peak) : null,
            window.PeakPercent,
            person,
            held.Profile is { } profile ? Profile(profile, today) : null,
            skills,
            profiled && timeOn ? Utilisation(approvedHours, window.AllocatedCapacityHours) : null);
    }

    public static SelfCapacity Self(PersonWindow held, StaffingWindow window) => new(
        Hours(held.Profile is not null, held.Window.AbsenceHours),
        held.Window.AllocatedPercent,
        Hours(held.Profile is not null, held.Window.CapacityHours),
        Day(window.From),
        held.Profile is not null,
        Day(window.To));

    /// <summary>
    /// Approved hours over allocated capacity, as a whole percentage (017 D-i). Null, not zero, for somebody nobody has allocated:
    /// 0% would call them idle when nobody planned their time.
    /// </summary>
    public static int? Utilisation(decimal? approvedHours, decimal allocatedCapacityHours) =>
        allocatedCapacityHours == 0
            ? null
            : decimal.ToInt32(Tcms.Http.TcmsDecimal.DivideHalfUp((approvedHours ?? 0m) * 100m, allocatedCapacityHours, 0));

    /// <summary>The Java <c>Period.between(since, today).getYears()</c>: whole years, negative for a date still to come.</summary>
    public static int WholeYears(DateOnly since, DateOnly today)
    {
        var months = ((today.Year - since.Year) * 12) + today.Month - since.Month;
        var days = today.Day - since.Day;
        if (months > 0 && days < 0)
        {
            months--;
        }
        else if (months < 0 && days > 0)
        {
            months++;
        }

        return months / 12;
    }

    /// <summary>A contract <c>date</c>, of which the generated converter writes the day alone.</summary>
    public static DateTimeOffset Day(DateOnly day) => new(day.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);

    private static double? Hours(bool profiled, decimal hours) => profiled ? decimal.ToDouble(hours) : null;

    private static AllocationSpan Span(AllocationRow row, IReadOnlyDictionary<Guid, ProjectLabel> projects)
    {
        var project = projects.GetValueOrDefault(row.ProjectId, Removed);
        return new AllocationSpan(Day(row.EndsOn), row.Percent, row.ProjectId, project.Key, project.Name, Day(row.StartsOn));
    }
}

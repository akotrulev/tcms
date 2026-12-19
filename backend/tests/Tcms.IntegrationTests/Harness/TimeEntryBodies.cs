using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness;

/// <summary><c>TimeEntryInput</c> for the two shapes the Java time tests log (plan 032 Q1).</summary>
public static class TimeEntryBodies
{
    public static TimeEntryInput Meeting(DateOnly day, double hours) =>
        new(hours, null, null, CalendarDay.Of(day), TimeSubjectType.MEETING);

    public static TimeEntryInput Issue(string issueKey, DateOnly day, double hours, string? note = null) =>
        new(hours, issueKey, note, CalendarDay.Of(day), TimeSubjectType.ISSUE);
}

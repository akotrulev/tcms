using Tcms.Http;

namespace Tcms.Staffing;

/// <summary>A profile body that may be written.</summary>
/// <param name="WeeklyHours">The one input to capacity, from 0 to 80.</param>
internal sealed record ProfileEdit(decimal WeeklyHours, string? JobTitle, string? Location, DateOnly? ExperienceSince)
{
    private const double MaxWeeklyHours = 80;

    /// <summary>The first thing wrong with the body, as its field and sentence, or the edit. One of the two is null.</summary>
    public static (ProfileEdit? Edit, (string Field, string Message)? Refusal) Validate(PersonProfileBody body)
    {
        if (body.WeeklyHours is not { } hours)
        {
            return Refused(
                "Say how many hours a week this person is contracted for. It is the only input to their capacity, and a profile "
                + "without it would show em dashes on every screen that has one.");
        }

        // The bound on the double: FromDouble throws past decimal's range, where the Java's BigDecimal answers the range error.
        return hours is >= 0 and <= MaxWeeklyHours
            ? (new ProfileEdit(TcmsDecimal.FromDouble(hours), body.JobTitle, body.Location, body.ExperienceSince), null)
            : Refused("Contracted hours run from 0 to 80 a week.");
    }

    private static (ProfileEdit?, (string, string)?) Refused(string message) => (null, ("weeklyHours", message));
}

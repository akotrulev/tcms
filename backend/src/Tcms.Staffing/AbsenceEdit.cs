using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Staffing;

/// <summary>An absence body that may be written.</summary>
/// <param name="DayFraction">The share of each day in the range that is away: 1 for a whole day (017 D-d).</param>
internal sealed record AbsenceEdit(DateOnly StartsOn, DateOnly EndsOn, AbsenceKind Kind, decimal DayFraction, string? Note)
{
    private const double MinDayFraction = 0.25;

    /// <summary>The first thing wrong with the body, as its field and sentence, or the edit. One of the two is null.</summary>
    public static (AbsenceEdit? Edit, (string Field, string Message)? Refusal) Validate(AbsenceBody body)
    {
        if (body.StartsOn is not { } startsOn || body.EndsOn is not { } endsOn)
        {
            return Refused("startsOn", "An absence needs a first and a last day.");
        }

        if (endsOn < startsOn)
        {
            return Refused("endsOn", "The last day cannot be before the first.");
        }

        if (body.Kind is null)
        {
            return Refused("kind", "Say what kind of absence this is.");
        }

        if (body.DayFraction is { } sent and not (>= MinDayFraction and <= 1))
        {
            return Refused(
                "dayFraction", "A day's absence runs from a quarter of it to all of it. Leave it out for a whole day.");
        }

        var fraction = body.DayFraction is { } share ? TcmsDecimal.FromDouble(share) : 1m;
        return (new AbsenceEdit(startsOn, endsOn, Enum.Parse<AbsenceKind>(body.Kind), fraction, body.Note), null);
    }

    private static (AbsenceEdit?, (string, string)?) Refused(string field, string message) => (null, (field, message));
}

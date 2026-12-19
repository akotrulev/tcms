using System.Globalization;

namespace Tcms.Time;

/// <summary>
/// Query parameters as the Java binds them: empty is absent, and a value of the wrong shape is a 400, not a default.
/// </summary>
internal static class TimeQuery
{
    /// <returns>False when the value is present and not a calendar date.</returns>
    public static bool TryDate(string? value, out DateOnly? date)
    {
        date = null;
        if (string.IsNullOrEmpty(value))
        {
            return true;
        }

        if (!DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
        {
            return false;
        }

        date = parsed;
        return true;
    }

    /// <returns>False when the value is present and not a whole number.</returns>
    public static bool TryNumber(string? value, out int? number)
    {
        number = null;
        if (string.IsNullOrEmpty(value))
        {
            return true;
        }

        if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
        {
            return false;
        }

        number = parsed;
        return true;
    }

    /// <summary>A repeated parameter as given; a single one split on commas, so <c>key=A-1,A-2</c> is two keys.</summary>
    public static IReadOnlyList<string> List(IReadOnlyList<string?> values) => values switch
    {
        [null or ""] => [],
        [{ } only] => only.Split(',', StringSplitOptions.TrimEntries),
        _ => [.. values.Select(value => value ?? string.Empty)],
    };
}

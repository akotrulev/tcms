using System.Globalization;

namespace Tcms.Staffing;

/// <summary>
/// Query parameters as the Java binds them: empty is absent, and a value of the wrong shape is a 400, not a default.
/// </summary>
internal static class StaffingQuery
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

    /// <summary>A repeated parameter as given; a single one split on commas.</summary>
    /// <returns>False when a value is not an id.</returns>
    public static bool TryIds(IReadOnlyList<string?>? values, out IReadOnlyList<Guid> ids)
    {
        IReadOnlyList<string?> given = values switch
        {
            null or [null or ""] => [],
            [{ } only] => only.Split(',', StringSplitOptions.TrimEntries),
            _ => values,
        };
        var parsed = new List<Guid>(given.Count);
        ids = parsed;
        foreach (var value in given)
        {
            if (!Guid.TryParse(value, out var id))
            {
                return false;
            }

            parsed.Add(id);
        }

        return true;
    }
}

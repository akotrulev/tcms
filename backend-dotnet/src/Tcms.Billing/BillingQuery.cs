using System.Globalization;

namespace Tcms.Billing;

/// <summary>Query parameters as the Java binds them: empty is absent, and a value of the wrong shape is a 400, not a default.</summary>
internal static class BillingQuery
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

    /// <returns>False when the value is present and not an id.</returns>
    public static bool TryId(string? value, out Guid? id)
    {
        id = null;
        if (string.IsNullOrEmpty(value))
        {
            return true;
        }

        if (!Guid.TryParse(value, out var parsed))
        {
            return false;
        }

        id = parsed;
        return true;
    }
}

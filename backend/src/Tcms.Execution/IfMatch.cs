using System.Globalization;

namespace Tcms.Execution;

/// <summary>
/// The <c>If-Match</c> header as this module's writes read it — the Java controllers' <c>parseIfMatch</c>. HTTP quotes entity
/// tags, so a quoted number is accepted; a weak tag is not, since weak comparison is wrong for a lost-update check.
/// </summary>
internal static class IfMatch
{
    /// <summary>False for a header that is not a version; a missing one is a null <paramref name="version"/>.</summary>
    public static bool TryParse(string? header, out long? version)
    {
        version = null;
        if (string.IsNullOrWhiteSpace(header))
        {
            return true;
        }

        var value = header.Trim();
        if (value.Length > 1 && value[0] == '"' && value[^1] == '"')
        {
            value = value[1..^1];
        }

        if (!long.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var parsed))
        {
            return false;
        }

        version = parsed;
        return true;
    }
}

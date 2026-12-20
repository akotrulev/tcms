using System.Globalization;
using System.Text.RegularExpressions;

namespace Tcms.Tenancy.Persistence;

/// <summary>
/// Orders migration scripts by the number in their <c>V&lt;n&gt;__</c> prefix, as Flyway did. DbUp sorts
/// names as text, and <c>V10__staffing.sql</c> sorts before <c>V2__pm_foundation.sql</c> as text.
/// </summary>
public sealed partial class MigrationScriptOrder : IComparer<string>
{
    public static readonly MigrationScriptOrder Instance = new();

    private MigrationScriptOrder()
    {
    }

    /// <summary>The <c>n</c> of a <c>V&lt;n&gt;__&lt;description&gt;.sql</c> name.</summary>
    /// <exception cref="FormatException">The name is not a versioned migration.</exception>
    public static int VersionOf(string scriptName)
    {
        ArgumentNullException.ThrowIfNull(scriptName);
        var match = VersionedName().Match(scriptName);
        if (!match.Success)
        {
            throw new FormatException($"'{scriptName}' is not a migration name: expected V<n>__<description>.sql.");
        }

        return int.Parse(match.Groups[1].ValueSpan, NumberStyles.None, CultureInfo.InvariantCulture);
    }

    /// <summary>By version; equal only for the same name, because DbUp also matches the journal with it.</summary>
    public int Compare(string? x, string? y)
    {
        ArgumentNullException.ThrowIfNull(x);
        ArgumentNullException.ThrowIfNull(y);
        var byVersion = VersionOf(x).CompareTo(VersionOf(y));
        return byVersion != 0 ? byVersion : string.CompareOrdinal(x, y);
    }

    [GeneratedRegex(@"\AV([0-9]{1,9})__[^/\\]+\.sql\z", RegexOptions.CultureInvariant)]
    private static partial Regex VersionedName();
}

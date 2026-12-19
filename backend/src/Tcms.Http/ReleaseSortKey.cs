using System.Globalization;
using System.Text.RegularExpressions;

namespace Tcms.Http;

/// <summary>
/// <c>test_run.release_sort_key</c> and <c>release.sort_key</c>: a release version spelled so that text
/// collation agrees with version order. Without it <c>"1.10"</c> sorts before <c>"1.9"</c> and every
/// latest-release query is wrong, silently.
/// </summary>
/// <remarks>
/// <para>
/// <c>%05d.%05d.%05d.&lt;precedence&gt;&lt;suffix&gt;</c>. A leading <c>v</c> is dropped; an absent minor or
/// patch is zero. The precedence flag is <c>0</c> for a pre-release (<c>-rc.1</c>) and <c>1</c> otherwise
/// (build metadata, <c>+build.7</c>, is not a pre-release), so a release's key is never a prefix of its
/// own candidate's and the candidate sorts first. The flag is a digit, not a <c>~</c> sentinel, because
/// Postgres orders this column under a libc collation that weights punctuation below letters; a digit
/// compares at the primary level under libc, C and ICU alike.
/// </para>
/// <para>
/// Known limit, kept from the Java: two pre-releases compare as text, so <c>-rc.10</c> sorts before
/// <c>-rc.9</c>. A value that does not parse (<c>nightly</c>, <c>1.2 patch set</c>) falls back to itself,
/// so non-semver releases sort among themselves and after every padded one. <c>2026-W31</c> parses: the
/// year is the major and <c>-W31</c> the suffix.
/// </para>
/// </remarks>
public static partial class ReleaseSortKey
{
    private const string PreRelease = "0";
    private const string Released = "1";

    /// <returns>The key, or null when there is no release: a run without one has no place in a release
    /// ordering, and <c>00000.00000.00000</c> would file it ahead of every real release.</returns>
    public static string? Of(string? releaseVersion)
    {
        if (string.IsNullOrWhiteSpace(releaseVersion))
        {
            return null;
        }

        var value = releaseVersion.Trim();
        var matched = Semver().Match(value);
        if (!matched.Success)
        {
            return value;
        }

        var suffix = matched.Groups[4].Value;
        if (suffix.Length > 0 && !suffix.StartsWith('-') && !suffix.StartsWith('+'))
        {
            return value;
        }

        return string.Join('.', Pad(matched.Groups[1]), Pad(matched.Groups[2]), Pad(matched.Groups[3]))
            + "." + (suffix.StartsWith('-') ? PreRelease : Released) + suffix;
    }

    private static string Pad(Group component) =>
        (component.Success ? int.Parse(component.Value, CultureInfo.InvariantCulture) : 0)
        .ToString("D5", CultureInfo.InvariantCulture);

    [GeneratedRegex(@"^v?([0-9]{1,5})(?:\.([0-9]{1,5}))?(?:\.([0-9]{1,5}))?(.*)\z", RegexOptions.CultureInvariant)]
    private static partial Regex Semver();
}

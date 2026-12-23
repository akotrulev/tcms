using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Tcms.Tracker.Releases.Runbooks;

/// <summary>
/// The check lines of a sheet entry (plan 045 §2): the non-empty lines under its <b>Check</b> heading, up to the next heading,
/// each named by a hash of its normalised text. Pure.
/// </summary>
/// <remarks>
/// The name ignores the list marker, the checkbox, letter case, inner spacing and closing punctuation, so tidying a line keeps
/// the tests that carry it and rewording it does not. The heading is <c>## Check</c>, or <c>**Check**</c> on a line of its own;
/// under the second form another bold line is the next heading.
/// </remarks>
internal static partial class CheckLines
{
    private const int TimeoutMilliseconds = 1000;
    private const int IdLength = 16;

    /// <summary>In the entry's order; lines that come to the same name are one check, with the first one's text.</summary>
    public static IReadOnlyList<CheckLine> Read(string body)
    {
        ArgumentNullException.ThrowIfNull(body);
        return UnderCheck(body)
            .Select(line => Marker().Replace(line, string.Empty))
            .Select(text => (Text: text, Normalised: Normalise(text)))
            .Where(line => line.Normalised.Length > 0)
            .Select(line => new CheckLine(IdOf(line.Normalised), line.Text))
            .DistinctBy(check => check.CheckId, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>The lines of every Check section, trimmed.</summary>
    private static IEnumerable<string> UnderCheck(string body)
    {
        var inside = false;
        var boldEnds = false;
        foreach (var line in body.Split('\n').Select(raw => raw.Trim()).Where(line => line.Length > 0))
        {
            if (CheckHeading().IsMatch(line))
            {
                inside = true;
                boldEnds = line.StartsWith('*');
            }
            else if (HashHeading().IsMatch(line) || (boldEnds && BoldLine().IsMatch(line)))
            {
                inside = false;
            }
            else if (inside)
            {
                yield return line;
            }
        }
    }

    private static string Normalise(string text) =>
        Spaces().Replace(text.ToLowerInvariant(), " ").TrimEnd(' ', '.', ';', ':');

    private static string IdOf(string normalised) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(normalised)))[..IdLength];

    [GeneratedRegex(
        @"^(#{1,6}\s+(\*\*)?Check:?(\*\*)?:?(\s+#+)?|\*\*Check:?\*\*:?)$", RegexOptions.IgnoreCase, TimeoutMilliseconds)]
    private static partial Regex CheckHeading();

    [GeneratedRegex(@"^#{1,6}(\s|$)", RegexOptions.None, TimeoutMilliseconds)]
    private static partial Regex HashHeading();

    [GeneratedRegex(@"^\*\*[^*]+\*\*:?$", RegexOptions.None, TimeoutMilliseconds)]
    private static partial Regex BoldLine();

    [GeneratedRegex(@"^(([-*+]|\d{1,9}[.)])(\s+|$))?(\[[ xX]\](\s+|$))?", RegexOptions.None, TimeoutMilliseconds)]
    private static partial Regex Marker();

    [GeneratedRegex(@"\s+", RegexOptions.None, TimeoutMilliseconds)]
    private static partial Regex Spaces();
}

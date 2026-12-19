using System.Text.RegularExpressions;

namespace Tcms.Documentation.Links;

/// <summary>
/// The address a link stores — <c>http</c> and <c>https</c> and nothing else. A security bound: the SPA renders it as an anchor's
/// <c>href</c>, where <c>javascript:</c> and <c>data:</c> execute. Restated from <c>execution</c>'s, which this module may not see.
/// </summary>
internal static partial class LinkUrl
{
    private const string Malformed = "That is not a valid address.";

    /// <summary>
    /// Why <paramref name="submitted"/> cannot be linked, or null. The characters <c>java.net.URI</c> refuses are refused first,
    /// because <see cref="Uri"/> would quietly escape them and the stored string is what a browser is handed.
    /// </summary>
    /// <param name="submitted">As sent; surrounding whitespace is not part of the address.</param>
    /// <param name="absent">The sentence for no address at all.</param>
    public static string? Refusal(string? submitted, string absent)
    {
        if (string.IsNullOrWhiteSpace(submitted))
        {
            return absent;
        }

        var value = submitted.Trim();
        if (Illegal().IsMatch(value) || value[0] == ':')
        {
            return Malformed;
        }

        var scheme = Scheme().Match(value);
        if (!scheme.Success
            || !(scheme.Groups[1].Value.Equals("http", StringComparison.OrdinalIgnoreCase)
                || scheme.Groups[1].Value.Equals("https", StringComparison.OrdinalIgnoreCase)))
        {
            return "Links must start with http:// or https://.";
        }

        if (!Authority().IsMatch(value))
        {
            return "That address names no site.";
        }

        return Uri.TryCreate(value, UriKind.Absolute, out var parsed) && parsed.Host.Length > 0 ? null : Malformed;
    }

    /// <summary>A space, a control, one of <c>" &lt; &gt; \ ^ ` { | }</c>, a <c>%</c> with no two hex digits, a second <c>#</c>.</summary>
    [GeneratedRegex("""[\s\p{Cc}"<>\\^`{|}]|%(?![0-9A-Fa-f]{2})|#[^#]*#""")]
    private static partial Regex Illegal();

    [GeneratedRegex("^([A-Za-z][A-Za-z0-9+.-]*):")]
    private static partial Regex Scheme();

    /// <summary>Two slashes and something before the path: <c>http:x</c> and <c>http:///x</c> name no site.</summary>
    [GeneratedRegex("^[A-Za-z]+://[^/?#]")]
    private static partial Regex Authority();
}

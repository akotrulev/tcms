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

        if (!HttpScheme().IsMatch(value))
        {
            return "Links must start with http:// or https://.";
        }

        if (!Authority().IsMatch(value))
        {
            return "That address names no site.";
        }

        return Uri.TryCreate(value, UriKind.Absolute, out var parsed) && parsed.Host.Length > 0 ? null : Malformed;
    }

    /// <summary>
    /// Whether <c>java.net.URI</c> parses <paramref name="value"/> with an <c>http</c> or <c>https</c> scheme. The artifact register
    /// asks no more than this; <see cref="Refusal"/> also asks for a site.
    /// </summary>
    public static bool IsHttpUri(string value) =>
        !Illegal().IsMatch(value) && HttpScheme().Match(value) is { Success: true } scheme && !Empty().IsMatch(value[scheme.Length..]);

    /// <summary>A space, a control, one of <c>" &lt; &gt; \ ^ ` { | }</c>, a <c>%</c> with no two hex digits, a second <c>#</c>.</summary>
    [GeneratedRegex("""[\s\p{Cc}"<>\\^`{|}]|%(?![0-9A-Fa-f]{2})|#[^#]*#""")]
    private static partial Regex Illegal();

    [GeneratedRegex("^https?:", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex HttpScheme();

    /// <summary>What may not follow the scheme: nothing, a fragment alone, or two slashes and nothing.</summary>
    [GeneratedRegex("^(#.*|//)?$")]
    private static partial Regex Empty();

    /// <summary>Two slashes and something before the path: <c>http:x</c> and <c>http:///x</c> name no site.</summary>
    [GeneratedRegex("^[A-Za-z]+://[^/?#]")]
    private static partial Regex Authority();
}

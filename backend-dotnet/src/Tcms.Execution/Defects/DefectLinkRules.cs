using System.Text.RegularExpressions;

namespace Tcms.Execution.Defects;

/// <summary>
/// The validation of a defect link — the Java <c>DefectLinkService</c>'s <c>validate</c>. The scheme bound is a security one:
/// three screens render the address as an anchor's <c>href</c>, where <c>javascript:</c> and <c>data:</c> execute.
/// </summary>
internal static partial class DefectLinkRules
{
    private const string Malformed = "That is not a valid address.";
    private const string WrongScheme = "Links must start with http:// or https://.";
    private const string NoSite = "That address names no site.";

    public static IReadOnlyDictionary<string, IReadOnlyList<string>> Validate(DefectLinkBody body)
    {
        var errors = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(body.ExternalKey))
        {
            errors["externalKey"] = ["Give the defect's id in the tracker."];
        }

        if (UrlError(body.Url) is { } refused)
        {
            errors["url"] = [refused];
        }

        return errors;
    }

    /// <summary>
    /// The characters <c>java.net.URI</c> refuses are refused first, because <see cref="Uri"/> would quietly escape them and
    /// the stored string is what a browser is handed.
    /// </summary>
    private static string? UrlError(string? submitted)
    {
        if (string.IsNullOrWhiteSpace(submitted))
        {
            return "Give the address of the defect.";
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
            return WrongScheme;
        }

        if (!Authority().IsMatch(value))
        {
            return NoSite;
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

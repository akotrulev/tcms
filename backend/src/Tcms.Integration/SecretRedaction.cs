using System.Text.RegularExpressions;

namespace Tcms.Integration;

/// <summary>
/// Removes a credential from a message before it is stored or shown — the Java <c>SecretRedaction</c>. Every URL also loses its
/// path and query: a webhook URL is the credential, and a partial quote of it is still a leak. The host stays.
/// </summary>
internal static partial class SecretRedaction
{
    public const string Replacement = "[redacted]";

    public static string Apply(string text, string? secret)
    {
        ArgumentNullException.ThrowIfNull(text);
        var redacted = string.IsNullOrWhiteSpace(secret)
            ? text
            : text.Replace(secret.Trim(), Replacement, StringComparison.Ordinal);
        return Url().Replace(redacted, "$1/" + Replacement);
    }

    [GeneratedRegex("""(https?://[^/\s]+)[^\s"']*""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Url();
}

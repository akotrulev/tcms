using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;

namespace Tcms.Auth;

internal static class BearerCredential
{
    private const string Scheme = "Bearer ";

    /// <summary>The <c>Authorization: Bearer</c> value, or null when there is none. The scheme is case-insensitive, as
    /// Spring's <c>DefaultBearerTokenResolver</c> read it (RFC 7235 §2.1).</summary>
    public static string? Of(HttpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var header = request.Headers[HeaderNames.Authorization].ToString();
        return header.StartsWith(Scheme, StringComparison.OrdinalIgnoreCase) && header.Length > Scheme.Length
            ? header[Scheme.Length..]
            : null;
    }
}

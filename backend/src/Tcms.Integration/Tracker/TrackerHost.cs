namespace Tcms.Integration.Tracker;

/// <summary>One spelling of a tracker's address: identities are keyed to the text, so a trailing slash must not make a second host.</summary>
internal static class TrackerHost
{
    /// <summary>
    /// Trimmed, no trailing slash, and the scheme in lower case: the guard reads it in any case and the column's
    /// <c>https://%</c> check does not, which would answer a typed <c>HTTPS://</c> with a 500.
    /// </summary>
    public static string Normalise(string? baseUrl)
    {
        var trimmed = (baseUrl ?? string.Empty).Trim().TrimEnd('/');
        return trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            ? "https://" + trimmed["https://".Length..]
            : trimmed;
    }
}

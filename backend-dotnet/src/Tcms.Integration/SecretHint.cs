namespace Tcms.Integration;

/// <summary>Four end-anchored characters, for recognising a stored credential and never for using it — the Java <c>SecretHint</c>.</summary>
internal static class SecretHint
{
    private const int Kept = 4;

    private const string Mask = "…";

    public static string? Of(string? secret)
    {
        if (string.IsNullOrWhiteSpace(secret))
        {
            return null;
        }

        var trimmed = secret.Trim();
        return trimmed.Length <= Kept ? Mask : Mask + trimmed[^Kept..];
    }
}

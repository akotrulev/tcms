namespace Tcms.Auth;

/// <summary>The authentication scheme names: one policy scheme in front of the session and API-token handlers.</summary>
public static class AuthSchemes
{
    /// <summary>The default scheme: forwards a <c>tcms_…</c> bearer to <see cref="ApiToken"/> and anything else to <see cref="Session"/>.</summary>
    public const string Default = "Tcms";

    public const string Session = "TcmsSession";

    public const string ApiToken = "TcmsApiToken";
}

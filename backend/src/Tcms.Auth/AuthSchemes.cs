namespace Tcms.Auth;

/// <summary>The authentication scheme names: one policy scheme in front of the session, API-token and assistant handlers.</summary>
public static class AuthSchemes
{
    /// <summary>The default scheme: forwards a <c>tcms_…</c> bearer to <see cref="ApiToken"/>, an <c>at+assist</c> one to
    /// <see cref="Assistant"/> and anything else to <see cref="Session"/>.</summary>
    public const string Default = "Tcms";

    public const string Session = "TcmsSession";

    public const string ApiToken = "TcmsApiToken";

    public const string Assistant = "TcmsAssistant";
}

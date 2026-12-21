namespace Tcms.Identity.Persistence;

/// <summary><c>api_token.purpose</c>: what a row is, and which lists it stays out of (plan 039).</summary>
public static class ApiTokenPurpose
{
    /// <summary>What a person mints and sees.</summary>
    public const string Api = "API";

    public const string InAppAssistant = "IN_APP_ASSISTANT";

    public const string ServerAgent = "SERVER_AGENT";
}

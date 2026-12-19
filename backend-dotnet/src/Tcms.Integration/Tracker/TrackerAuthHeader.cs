using System.Net.Http.Headers;
using System.Text;
using Tcms.Http.Contract;

namespace Tcms.Integration.Tracker;

/// <summary>How each provider takes a personal access token.</summary>
internal static class TrackerAuthHeader
{
    public static AuthenticationHeaderValue Of(TrackerCredential credential) => credential.Provider switch
    {
        TrackerProvider.JIRA_CLOUD => Basic(credential.AccountId ?? string.Empty, credential.Secret),
        TrackerProvider.JIRA_DC => new AuthenticationHeaderValue("Bearer", credential.Secret),
        TrackerProvider.AZURE_DEVOPS => Basic(string.Empty, credential.Secret),
        _ => throw new InvalidOperationException($"No authentication for {credential.Provider}."),
    };

    private static AuthenticationHeaderValue Basic(string user, string secret) =>
        new("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{user}:{secret}")));
}

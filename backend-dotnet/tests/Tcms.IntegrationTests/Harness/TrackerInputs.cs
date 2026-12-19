using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness;

/// <summary>The tracker services' inputs, as the Java <c>TrackerConnectionTest</c> and <c>TrackerIssueEndpointTest</c> wrote them.</summary>
public static class TrackerInputs
{
    public const string Jira = "https://acme.atlassian.net";

    public const string AzureDevOpsHost = "https://dev.azure.com";

    /// <summary>A Jira Cloud binding of <paramref name="externalProject"/> at <paramref name="baseUrl"/>, enabled and asking to be the default.</summary>
    public static TrackerBindingInput JiraBinding(string externalProject, string baseUrl = Jira, bool isDefault = true) =>
        new(baseUrl, new Dictionary<string, object>(), true, externalProject, isDefault, TrackerProvider.JIRA_CLOUD);

    /// <summary>A second host's binding, asking to be the default.</summary>
    public static TrackerBindingInput AzureDevOpsBinding() =>
        new(AzureDevOpsHost, new Dictionary<string, object>(), true, "acme/payments", true, TrackerProvider.AZURE_DEVOPS);

    /// <summary>A Jira Cloud connection with <paramref name="token"/>, signing in as <paramref name="accountId"/>.</summary>
    public static TrackerIdentityInput Connection(
        string token, string baseUrl = Jira, string? accountId = "eng@acme.test") =>
        new(accountId, TrackerIdentityInputAuthMethod.PAT, baseUrl, null, TrackerProvider.JIRA_CLOUD, token);
}

namespace Tcms.IntegrationTests.Harness;

/// <summary>The request bodies of the integration module's write routes, member by member (plan 029 Q3).</summary>
public static class IntegrationBodies
{
    /// <summary>
    /// A public IP literal (TEST-NET-1): https, and allowed by the outbound guard with no name to resolve. No route test
    /// makes either backend connect to it.
    /// </summary>
    public const string PublicHost = "https://192.0.2.10";

    public const string TrackerToken = "atl-token-EnDsWiThThIs";

    /// <summary>A channel with one subscription to run completions; a null <paramref name="secret"/> is left out.</summary>
    public static CaseBody Channel(string name, string kind = "SLACK", string? secret = NotificationInputs.Webhook)
    {
        var body = new CaseBody()
            .With("kind", kind)
            .With("name", name)
            .With("enabled", true)
            .With("recipients", Array.Empty<string>())
            .With("subscriptions", new[] { Subscription("execution.run_completed") });
        return secret is null ? body : body.With("secret", secret);
    }

    public static CaseBody Subscription(string eventType) => new CaseBody().With("eventType", eventType).With("minFailures", 0);

    /// <summary>A Jira Cloud binding that does not ask to be the default.</summary>
    public static CaseBody Binding(string externalProject, string baseUrl = PublicHost) =>
        new CaseBody()
            .With("provider", "JIRA_CLOUD")
            .With("baseUrl", baseUrl)
            .With("externalProject", externalProject)
            .With("config", new Dictionary<string, string>())
            .With("isDefault", false)
            .With("enabled", true);

    /// <summary>A Jira Cloud connection to <see cref="PublicHost"/> with <see cref="TrackerToken"/>.</summary>
    public static CaseBody Identity() =>
        new CaseBody()
            .With("provider", "JIRA_CLOUD")
            .With("baseUrl", PublicHost)
            .With("authMethod", "PAT")
            .With("secret", TrackerToken)
            .With("accountId", "eng@acme.test");

    public static CaseBody Issue(string title) =>
        new CaseBody().With("title", title).With("description", "body");
}

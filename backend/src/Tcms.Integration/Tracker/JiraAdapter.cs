using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Tcms.Http.Contract;

namespace Tcms.Integration.Tracker;

/// <summary>
/// Jira Cloud (REST v3) and Jira Data Center (v2) — the Java <c>JiraAdapter</c>. Built against the documented shapes and
/// unverified against a real Jira.
/// </summary>
internal sealed class JiraAdapter(TrackerClient client) : ITrackerPort
{
    public bool Supports(TrackerProvider provider) => provider is TrackerProvider.JIRA_CLOUD or TrackerProvider.JIRA_DC;

    public async Task<IReadOnlyList<TrackerIssue>> SearchAsync(
        TrackerCredential credential, TrackerBindingTarget target, string query, int limit, CancellationToken cancellationToken)
    {
        var url = $"{target.BaseUrl}{Api(credential.Provider)}/search/jql?maxResults={limit}&fields=summary,status"
            + $"&jql={Uri.EscapeDataString(Jql(target, query))}";
        var body = await GetAsync(credential, TrackerOperations.Search, url, cancellationToken);
        return body.Items("issues").Select(issue => ToIssue(target, issue)).ToList();
    }

    public async Task<TrackerIssue?> GetAsync(
        TrackerCredential credential, TrackerBindingTarget target, string issueId, CancellationToken cancellationToken)
    {
        var url = $"{target.BaseUrl}{Api(credential.Provider)}/issue/{Uri.EscapeDataString(issueId)}?fields=summary,status";
        try
        {
            return ToIssue(target, await GetAsync(credential, TrackerOperations.Get, url, cancellationToken));
        }
        catch (TrackerUnavailableException)
        {
            // Not visible, gone and unreachable read the same: the preview says nothing about which.
            return null;
        }
    }

    public async Task<TrackerIssue> CreateAsync(
        TrackerCredential credential, TrackerBindingTarget target, TrackerDraft draft, CancellationToken cancellationToken)
    {
        var fields = new JsonObject
        {
            ["project"] = new JsonObject { ["key"] = target.ExternalProject },
            ["summary"] = draft.Title,
            ["issuetype"] = new JsonObject { ["name"] = draft.IssueType ?? "Bug" },
        };
        if (draft.Body is { } body)
        {
            fields["description"] = credential.Provider == TrackerProvider.JIRA_CLOUD ? DocumentFormat(body) : body;
        }

        using var content = JsonContent.Create(new JsonObject { ["fields"] = fields });
        var created = await client.SendAsync(
            credential,
            TrackerOperations.Create,
            HttpMethod.Post,
            $"{target.BaseUrl}{Api(credential.Provider)}/issue",
            content,
            cancellationToken);
        var id = created.Text("id");
        var key = created.Text("key");

        // The create answers no title or status, so read them back; an issue that was made is answered either way.
        return await GetAsync(credential, target, id, cancellationToken)
            ?? new TrackerIssue(
                target.BindingId, id, key, credential.Provider, TrackerIssueStatusCategory.TODO, string.Empty, draft.Title,
                BrowseUrl(target, key));
    }

    public Task VerifyAsync(TrackerCredential credential, CancellationToken cancellationToken) =>
        GetAsync(credential, TrackerOperations.Verify, $"{credential.BaseUrl}{Api(credential.Provider)}/myself", cancellationToken);

    private static string Api(TrackerProvider provider) => provider == TrackerProvider.JIRA_CLOUD ? "/rest/api/3" : "/rest/api/2";

    /// <summary>The person's text is quoted and stripped of what would close the quote.</summary>
    private static string Jql(TrackerBindingTarget target, string query)
    {
        var scope = target.Setting("jql");
        var within = !string.IsNullOrWhiteSpace(scope)
            ? $"({scope})"
            : $"project = \"{target.ExternalProject.Replace("\"", string.Empty, StringComparison.Ordinal)}\"";
        var text = query.Replace("\"", string.Empty, StringComparison.Ordinal).Replace("\\", string.Empty, StringComparison.Ordinal);
        return $"{within} AND text ~ \"{text}\" ORDER BY updated DESC";
    }

    private static TrackerIssue ToIssue(TrackerBindingTarget target, JsonElement issue)
    {
        var key = issue.Text("key");
        return new TrackerIssue(
            target.BindingId,
            issue.Text("id"),
            key,
            target.Provider,
            issue.Text("fields", "status", "statusCategory", "key") switch
            {
                "done" => TrackerIssueStatusCategory.DONE,
                "indeterminate" => TrackerIssueStatusCategory.IN_PROGRESS,
                _ => TrackerIssueStatusCategory.TODO,
            },
            issue.Text("fields", "status", "name"),
            issue.Text("fields", "summary"),
            BrowseUrl(target, key));
    }

    private static string BrowseUrl(TrackerBindingTarget target, string key) => $"{target.BaseUrl}/browse/{key}";

    /// <summary>Jira Cloud takes a description only as an Atlassian Document.</summary>
    private static JsonObject DocumentFormat(string text) => new()
    {
        ["type"] = "doc",
        ["version"] = 1,
        ["content"] = new JsonArray(new JsonObject
        {
            ["type"] = "paragraph",
            ["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = text }),
        }),
    };

    private Task<JsonElement> GetAsync(
        TrackerCredential credential, string operation, string url, CancellationToken cancellationToken) =>
        client.SendAsync(credential, operation, HttpMethod.Get, url, null, cancellationToken);
}

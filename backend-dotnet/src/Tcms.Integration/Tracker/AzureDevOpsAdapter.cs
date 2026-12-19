using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Tcms.Http.Contract;

namespace Tcms.Integration.Tracker;

/// <summary>
/// Azure DevOps work items (API 7.1) — the Java <c>AzureDevOpsAdapter</c>. A binding's external project is
/// <c>organization/project</c>. Built against the documented shapes and unverified against a real Azure DevOps.
/// </summary>
internal sealed class AzureDevOpsAdapter(TrackerClient client) : ITrackerPort
{
    private const string ApiVersion = "7.1";

    public bool Supports(TrackerProvider provider) => provider == TrackerProvider.AZURE_DEVOPS;

    public async Task<IReadOnlyList<TrackerIssue>> SearchAsync(
        TrackerCredential credential, TrackerBindingTarget target, string query, int limit, CancellationToken cancellationToken)
    {
        // A query answers ids only, so the titles take a second call.
        using var content = JsonContent.Create(new JsonObject { ["query"] = Wiql(target, query) });
        var result = await client.SendAsync(
            credential,
            TrackerOperations.Search,
            HttpMethod.Post,
            $"{Scope(target)}/_apis/wit/wiql?api-version={ApiVersion}&$top={limit}",
            content,
            cancellationToken);
        var ids = result.Items("workItems").Select(item => item.Text("id")).Where(id => id.Length > 0).Take(limit).ToList();
        if (ids.Count == 0)
        {
            return [];
        }

        var batch = await GetAsync(
            credential,
            TrackerOperations.Search,
            $"{target.BaseUrl}/{Organization(target)}/_apis/wit/workitems?ids={string.Join(',', ids.Select(Uri.EscapeDataString))}"
            + $"&fields=System.Title,System.State&api-version={ApiVersion}",
            cancellationToken);
        return batch.Items("value").Select(item => ToIssue(target, item)).ToList();
    }

    public async Task<TrackerIssue?> GetAsync(
        TrackerCredential credential, TrackerBindingTarget target, string issueId, CancellationToken cancellationToken)
    {
        var url = $"{target.BaseUrl}/{Organization(target)}/_apis/wit/workitems/{Uri.EscapeDataString(issueId)}"
            + $"?fields=System.Title,System.State&api-version={ApiVersion}";
        try
        {
            return ToIssue(target, await GetAsync(credential, TrackerOperations.Get, url, cancellationToken));
        }
        catch (TrackerUnavailableException)
        {
            return null;
        }
    }

    public async Task<TrackerIssue> CreateAsync(
        TrackerCredential credential, TrackerBindingTarget target, TrackerDraft draft, CancellationToken cancellationToken)
    {
        var type = draft.IssueType ?? target.Setting("workItemType") ?? "Bug";
        var patch = new JsonArray(Add("/fields/System.Title", draft.Title));
        if (draft.Body is { } body)
        {
            patch.Add((JsonNode)Add("/fields/System.Description", body));
        }

        if (!string.IsNullOrWhiteSpace(draft.AreaPath))
        {
            patch.Add((JsonNode)Add("/fields/System.AreaPath", draft.AreaPath));
        }

        using var content = JsonContent.Create(patch, new MediaTypeHeaderValue("application/json-patch+json"));
        var created = await client.SendAsync(
            credential,
            TrackerOperations.Create,
            HttpMethod.Post,
            $"{Scope(target)}/_apis/wit/workitems/${Uri.EscapeDataString(type)}?api-version={ApiVersion}",
            content,
            cancellationToken);
        return ToIssue(target, created);
    }

    public Task VerifyAsync(TrackerCredential credential, CancellationToken cancellationToken) =>
        GetAsync(
            credential,
            TrackerOperations.Verify,
            $"{credential.BaseUrl}/_apis/projects?api-version={ApiVersion}&$top=1",
            cancellationToken);

    private static JsonObject Add(string path, string value) => new() { ["op"] = "add", ["path"] = path, ["value"] = value };

    private static string Organization(TrackerBindingTarget target) => target.ExternalProject.Split('/')[0];

    private static string Scope(TrackerBindingTarget target) => $"{target.BaseUrl}/{target.ExternalProject}";

    /// <summary>The person's text is quoted and stripped of what would close the quote.</summary>
    private static string Wiql(TrackerBindingTarget target, string query)
    {
        var scope = target.Setting("wiql");
        var where = !string.IsNullOrWhiteSpace(scope) ? $"({scope})" : "[System.TeamProject] = @project";
        var text = query.Replace("'", string.Empty, StringComparison.Ordinal).Replace("\\", string.Empty, StringComparison.Ordinal);
        return $"SELECT [System.Id] FROM WorkItems WHERE {where} AND [System.Title] CONTAINS '{text}' ORDER BY [System.ChangedDate] DESC";
    }

    private static TrackerIssue ToIssue(TrackerBindingTarget target, JsonElement item)
    {
        // Azure DevOps has no second identifier: the id is what people say and what the URL takes.
        var id = item.Text("id");
        var state = item.Text("fields", "System.State");
        return new TrackerIssue(
            target.BindingId,
            id,
            id,
            TrackerProvider.AZURE_DEVOPS,
            state switch
            {
                "Done" or "Closed" or "Completed" or "Resolved" or "Removed" => TrackerIssueStatusCategory.DONE,
                "Active" or "Committed" or "In Progress" or "Doing" => TrackerIssueStatusCategory.IN_PROGRESS,
                _ => TrackerIssueStatusCategory.TODO,
            },
            state,
            item.Text("fields", "System.Title"),
            $"{target.BaseUrl}/{Organization(target)}/_workitems/edit/{id}");
    }

    private Task<JsonElement> GetAsync(
        TrackerCredential credential, string operation, string url, CancellationToken cancellationToken) =>
        client.SendAsync(credential, operation, HttpMethod.Get, url, null, cancellationToken);
}

using System.Collections.Frozen;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Tcms.Http.Contract;

namespace Tcms.Tracker.Imports;

/// <summary>
/// Jira, both hostings — the Java <c>JiraImportSource</c>. Cloud and Data Center differ in the auth header and the API version;
/// the documents read are the same shape.
/// </summary>
/// <remarks>Built and unverified against a real site: every document this is tested with was written in this repository.</remarks>
internal sealed partial class JiraImportSource(ImportHttp http) : IImportSource
{
    /// <summary>Half of Jira's maximum, because every navigable field is asked for and a page is as wide as the site is customised.</summary>
    private const int PageSize = 50;

    /// <summary>A stop on a source that answers the same opaque page token for ever; far above any real project.</summary>
    private const int MaxPages = 2_000;

    /// <summary>Every navigable field: the dropped-field list cannot report a field that was never asked for.</summary>
    private const string Fields = "*navigable";

    private const string Unreadable =
        "The source's answer was not JSON this product could read. Check that the site address points at a Jira and not at a "
        + "login page in front of one.";

    /// <summary>The built-ins this product imports, by id: their display names are localised.</summary>
    private static readonly FrozenSet<string> ImportedFieldIds = new[]
    {
        "summary", "description", "issuetype", "status", "parent", "assignee", "reporter", "labels", "fixVersions", "created",
        "comment", "project", "issuekey",
    }.ToFrozenSet(StringComparer.Ordinal);

    public bool Supports(ImportProvider provider) => provider is ImportProvider.JIRA_CLOUD or ImportProvider.JIRA_DATA_CENTER;

    public async Task<IReadOnlyList<SourceProject>> ProjectsAsync(
        ImportConnection connection, CancellationToken cancellationToken)
    {
        var body = await GetAsync(connection, $"{Base(connection)}/project/search?maxResults=100&expand=insight", cancellationToken);
        return
        [
            .. body.Member("values").Items().Select(project => new SourceProject(
                project.Member("key").Text(),
                project.Member("name").Text(),
                // Cloud's alone, and absent where the site turned it off: 0 is "not disclosed", not "empty".
                project.Member("insight").Member("totalIssueCount").Number())),
        ];
    }

    public async Task<IReadOnlyList<string>> StatusNamesAsync(
        ImportConnection connection, string projectKey, CancellationToken cancellationToken)
    {
        var url = $"{Base(connection)}/project/{Uri.EscapeDataString(projectKey)}/statuses";
        var body = await GetAsync(connection, url, cancellationToken);
        return
        [
            .. body.Items()
                .SelectMany(type => type.Member("statuses").Items())
                .Select(status => status.Member("name").Text())
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Distinct(StringComparer.Ordinal),
        ];
    }

    public async Task<SourceProjectSnapshot> SnapshotAsync(
        ImportConnection connection, string projectKey, Action<int> onProgress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(onProgress);
        var catalogue = await FieldCatalogueAsync(connection, cancellationToken);
        var tally = new SnapshotTally();
        string? token = null;
        for (var page = 0; page < MaxPages; page++)
        {
            var body = await GetAsync(connection, SearchUrl(connection, projectKey, token), cancellationToken);
            foreach (var node in body.Member("issues").Items())
            {
                Read(node, tally);
            }

            onProgress(tally.Issues);
            token = body.Member("nextPageToken").Text();
            if (string.IsNullOrWhiteSpace(token) || body.Member("isLast").Flag())
            {
                break;
            }
        }

        return tally.Snapshot(catalogue);
    }

    private static void Read(JsonElement node, SnapshotTally tally)
    {
        var fields = node.Member("fields");
        var status = fields.Member("status");
        var statusName = status.Member("name").Text();
        tally.Status(statusName, status.Member("statusCategory").Member("key").Text());
        var type = fields.Member("issuetype");
        var typeName = type.Member("name").Text();
        tally.Type(typeName, type.Member("subtask").Flag());
        var fixVersions = fields.Member("fixVersions").Items().ToList();
        foreach (var version in fixVersions)
        {
            tally.Version(version.Member("name").Text(), version.Member("released").Flag());
        }

        var assignee = fields.Member("assignee");
        var reporter = fields.Member("reporter");
        Remember(assignee, tally);
        Remember(reporter, tally);
        var comments = Comments(fields, tally);
        tally.History(node.Member("changelog").Member("total").Number());
        CountFieldValues(fields, tally);

        var parent = fields.Member("parent").Member("key").Text();
        tally.Add(new SourceIssue(
            node.Member("key").Text(),
            typeName,
            statusName,
            fields.Member("summary").Text(),
            PlainText(fields.Member("description")),
            parent.Length == 0 ? null : parent,
            EpicKey(fields),
            EmailOf(assignee),
            EmailOf(reporter),
            [.. fields.Member("labels").Items().Select(label => label.Text())],
            [.. fixVersions.Select(version => version.Member("name").Text())],
            SprintNames(fields),
            // The source's order is the rank: the search's ORDER BY is what makes this index mean something.
            tally.Issues,
            fields.Member("created").Timestamp(),
            comments));
    }

    private static List<SourceComment> Comments(JsonElement fields, SnapshotTally tally)
    {
        var comments = new List<SourceComment>();
        foreach (var comment in fields.Member("comment").Member("comments").Items())
        {
            var author = comment.Member("author");
            Remember(author, tally);
            comments.Add(new SourceComment(
                author.Member("displayName").Text(),
                EmailOf(author),
                PlainText(comment.Member("body")) ?? string.Empty,
                comment.Member("created").Timestamp()));
        }

        return comments;
    }

    private static string Base(ImportConnection connection) =>
        connection.SiteUrl.TrimEnd('/')
        + (connection.Provider == ImportProvider.JIRA_CLOUD ? "/rest/api/3" : "/rest/api/2");

    /// <summary>Cloud's API token is the password half of HTTP Basic; Data Center's is a bearer token.</summary>
    private static AuthenticationHeaderValue Authorization(ImportConnection connection) =>
        connection.Provider == ImportProvider.JIRA_CLOUD
            ? new AuthenticationHeaderValue(
                "Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{connection.AccountEmail}:{connection.ApiToken}")))
            : new AuthenticationHeaderValue("Bearer", connection.ApiToken);

    /// <summary>The key is quoted into the JQL with its own quotes stripped, so it cannot compose a JQL fragment.</summary>
    private static string SearchUrl(ImportConnection connection, string projectKey, string? token)
    {
        var jql = $"project = \"{projectKey.Replace("\"", string.Empty, StringComparison.Ordinal)}\" ORDER BY created ASC";
        var url = $"{Base(connection)}/search/jql?maxResults={PageSize}&fields={Uri.EscapeDataString(Fields)}"
            + $"&expand=changelog&jql={Uri.EscapeDataString(jql)}";
        return token is null ? url : $"{url}&nextPageToken={Uri.EscapeDataString(token)}";
    }

    private Task<JsonElement> GetAsync(ImportConnection connection, string url, CancellationToken cancellationToken) =>
        http.GetAsync(url, Authorization(connection), Unreadable, cancellationToken);

    private async Task<IReadOnlyDictionary<string, SourceFieldMeta>> FieldCatalogueAsync(
        ImportConnection connection, CancellationToken cancellationToken)
    {
        var catalogue = new Dictionary<string, SourceFieldMeta>(StringComparer.Ordinal);
        var body = await GetAsync(connection, $"{Base(connection)}/field", cancellationToken);
        foreach (var field in body.Items())
        {
            var type = field.Member("schema").Member("type").Text();
            catalogue[field.Member("id").Text()] = new SourceFieldMeta(
                field.Member("name").Text(), type.Length == 0 ? "unknown" : type, field.Member("custom").Flag());
        }

        return catalogue;
    }

    /// <summary>A v2 string as it is, or the text nodes of a v3 Atlassian Document Format tree; formatting is lost.</summary>
    private static string? PlainText(JsonElement node)
    {
        if (node.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null)
        {
            return null;
        }

        if (node.ValueKind == JsonValueKind.String)
        {
            return node.GetString();
        }

        var collected = new StringBuilder();
        Collect(node, collected);
        return collected.Length == 0 ? null : collected.ToString().Trim();
    }

    private static void Collect(JsonElement node, StringBuilder into)
    {
        into.Append(node.Member("text").Text());
        if (node.Member("type").Text() == "paragraph" && into.Length > 0)
        {
            into.Append('\n');
        }

        foreach (var child in node.Member("content").Items())
        {
            Collect(child, into);
        }
    }

    /// <summary>Cloud hides the address unless the profile allows it, so this is often null.</summary>
    private static string? EmailOf(JsonElement person)
    {
        var email = person.Member("emailAddress").Text();
        return string.IsNullOrWhiteSpace(email) ? null : email;
    }

    private static void Remember(JsonElement person, SnapshotTally tally) =>
        tally.Person(person.Member("displayName").Text(), EmailOf(person));

    /// <summary>The epic link, found by shape: its custom field id differs from site to site.</summary>
    private static string? EpicKey(JsonElement fields) =>
        fields.Members()
            .Where(field => IsCustom(field.Name) && field.Value.ValueKind == JsonValueKind.String)
            .Select(field => field.Value.Text())
            .FirstOrDefault(value => IssueKey().IsMatch(value));

    /// <summary>Sprint names, from objects or from Data Center's legacy <c>"…,name=Sprint 4,…"</c> strings.</summary>
    private static List<string> SprintNames(JsonElement fields)
    {
        const string NameMarker = ",name=";
        var names = new List<string>();
        foreach (var member in fields.Members()
                     .Where(field => IsCustom(field.Name) && field.Value.ValueKind == JsonValueKind.Array)
                     .SelectMany(field => field.Value.Items()))
        {
            var text = member.ValueKind == JsonValueKind.String ? member.Text() : string.Empty;
            var at = text.IndexOf(NameMarker, StringComparison.Ordinal);
            if (member.Member("boardId").ValueKind != JsonValueKind.Undefined
                && member.Member("name").ValueKind != JsonValueKind.Undefined)
            {
                names.Add(member.Member("name").Text());
            }
            else if (at >= 0)
            {
                names.Add(text[(at + NameMarker.Length)..].Split(',')[0]);
            }
        }

        return [.. names.Distinct(StringComparer.Ordinal)];
    }

    private static void CountFieldValues(JsonElement fields, SnapshotTally tally)
    {
        foreach (var field in fields.Members())
        {
            if (!ImportedFieldIds.Contains(field.Name) && !field.Value.HoldsNothing())
            {
                tally.FieldValue(field.Name);
            }
        }
    }

    private static bool IsCustom(string fieldId) => fieldId.StartsWith("customfield_", StringComparison.Ordinal);

    [GeneratedRegex(@"^[A-Z][A-Z0-9_]*-[0-9]+\z")]
    private static partial Regex IssueKey();
}

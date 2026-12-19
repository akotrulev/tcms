using System.Collections.Frozen;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Tcms.Http.Contract;

namespace Tcms.Tracker.Imports;

/// <summary>
/// Azure DevOps — the Java <c>AzureDevOpsImportSource</c>. Three things differ from Jira: the token is the password of a Basic
/// pair with an empty user name; a whole project is a WIQL query for ids and then batches; and a batch does not keep the query's
/// order, which is the rank.
/// </summary>
/// <remarks>Built and unverified against a real organization: every document this is tested with was written in this repository.</remarks>
internal sealed partial class AzureDevOpsImportSource(ImportHttp http, ILogger<AzureDevOpsImportSource> logger) : IImportSource
{
    private const string ApiVersion = "7.1";

    /// <summary>Comments have a preview route only, which may change shape while everything else keeps working.</summary>
    private const string CommentsApiVersion = "7.1-preview.3";

    /// <summary>Azure DevOps refuses more ids than this in one call.</summary>
    private const int BatchSize = 200;

    /// <summary>The WIQL's <c>$top</c>: a stop on a query that matched an organization, far above any real project.</summary>
    private const int MaxIds = 100_000;

    private const int MaxProjects = 100;

    private const string CustomPrefix = "Custom.";

    private const string Unreadable =
        "The source's answer was not JSON this product could read. Check that the site address is the organization's — "
        + "https://dev.azure.com/your-org — and not a sign-in page in front of it.";

    /// <summary>The fields a run writes, by reference name, which is not localised.</summary>
    private static readonly FrozenSet<string> ImportedFields = new[]
    {
        "System.Id", "System.Title", "System.Description", "System.WorkItemType", "System.State", "System.Parent",
        "System.AssignedTo", "System.CreatedBy", "System.CreatedDate", "System.Tags", "System.TeamProject",
    }.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>
    /// Azure DevOps' record of its own storage, which is nobody's data and so not a loss. Board column, lane and area path are
    /// absent on purpose: those are losses.
    /// </summary>
    private static readonly FrozenSet<string> Bookkeeping = new[]
    {
        "System.Rev", "System.RevisedDate", "System.ChangedDate", "System.ChangedBy", "System.AuthorizedDate",
        "System.AuthorizedAs", "System.PersonId", "System.Watermark", "System.Reason", "System.CommentCount", "System.History",
        "System.AreaId", "System.IterationId", "System.NodeName", "System.IsDeleted", "System.BoardId", "System.BoardColumnDone",
        "System.ExternalLinkCount", "System.RelatedLinkCount", "System.HyperLinkCount", "System.AttachedFileCount",
        "System.RemoteLinkCount", "System.CommentVersionRef",
    }.ToFrozenSet(StringComparer.Ordinal);

    public bool Supports(ImportProvider provider) => provider == ImportProvider.AZURE_DEVOPS;

    /// <summary>A team project's name is its key; the count is 0, "not disclosed", until a snapshot reads it.</summary>
    public async Task<IReadOnlyList<SourceProject>> ProjectsAsync(
        ImportConnection connection, CancellationToken cancellationToken)
    {
        var url = $"{Base(connection)}/_apis/projects?api-version={ApiVersion}&$top={MaxProjects}";
        var body = await GetAsync(connection, url, cancellationToken);
        return
        [
            .. body.Member("value").Items()
                .Select(project => project.Member("name").Text())
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Select(name => new SourceProject(name, name, 0)),
        ];
    }

    /// <summary>States belong to work item types, so a project's workflow is the union of its types' states.</summary>
    public async Task<IReadOnlyList<string>> StatusNamesAsync(
        ImportConnection connection, string projectKey, CancellationToken cancellationToken)
    {
        var scope = Scope(connection, projectKey);
        var types = await GetAsync(connection, $"{scope}/_apis/wit/workitemtypes?api-version={ApiVersion}", cancellationToken);
        var names = new List<string>();
        foreach (var typeName in types.Member("value").Items().Select(type => type.Member("name").Text()))
        {
            if (string.IsNullOrWhiteSpace(typeName))
            {
                continue;
            }

            var url = $"{scope}/_apis/wit/workitemtypes/{Uri.EscapeDataString(typeName)}/states?api-version={ApiVersion}";
            var states = await GetAsync(connection, url, cancellationToken);
            names.AddRange(states.Member("value").Items().Select(state => state.Member("name").Text()));
        }

        return [.. names.Where(name => !string.IsNullOrWhiteSpace(name)).Distinct(StringComparer.Ordinal)];
    }

    public async Task<SourceProjectSnapshot> SnapshotAsync(
        ImportConnection connection, string projectKey, Action<int> onProgress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(onProgress);
        var ids = await WorkItemIdsAsync(connection, projectKey, cancellationToken);
        var catalogue = await FieldCatalogueAsync(connection, cancellationToken);
        var tally = new SnapshotTally();
        var unreadableHistories = 0;
        foreach (var batch in ids.Chunk(BatchSize))
        {
            var url = $"{Scope(connection, projectKey)}/_apis/wit/workitems?ids={string.Join(',', batch)}"
                + $"&$expand=all&errorPolicy=omit&api-version={ApiVersion}";
            var answer = await GetAsync(connection, url, cancellationToken);
            var byId = answer.Member("value").Items().ToLookup(item => item.Member("id").Text(), StringComparer.Ordinal);
            // The query's order, which is the rank; an id deleted since the query is a gap and not a failure.
            foreach (var id in batch.Where(byId.Contains))
            {
                var item = byId[id].First();
                var comments = await CommentsAsync(connection, projectKey, item.Member("fields"), id, tally, cancellationToken);
                if (await RevisionCountAsync(connection, projectKey, id, cancellationToken) is { } revisions)
                {
                    tally.History(revisions);
                }
                else
                {
                    unreadableHistories++;
                }

                Read(item, id, projectKey, comments, tally);
            }

            onProgress(tally.Issues);
        }

        if (unreadableHistories > 0)
        {
            LogUnreadableHistories(unreadableHistories);
        }

        return tally.Snapshot(catalogue);
    }

    private static void Read(
        JsonElement item, string id, string projectKey, IReadOnlyList<SourceComment> comments, SnapshotTally tally)
    {
        var fields = item.Member("fields");
        var statusName = fields.Member("System.State").Text();
        // No category: it is on the per-type states document only, and nothing above this port reads it.
        tally.Status(statusName, string.Empty);
        var typeName = fields.Member("System.WorkItemType").Text();
        tally.Type(typeName, IsLeaf(typeName));
        var assignee = fields.Member("System.AssignedTo");
        var creator = fields.Member("System.CreatedBy");
        Remember(assignee, tally);
        Remember(creator, tally);
        CountFieldValues(fields, tally);

        tally.Add(new SourceIssue(
            // The id is the key: Azure DevOps has no second identifier.
            id,
            typeName,
            statusName,
            fields.Member("System.Title").Text(),
            PlainText(fields.Member("System.Description")),
            ParentKey(item, fields),
            EpicKey: null,
            EmailOf(assignee),
            EmailOf(creator),
            Tags(fields.Member("System.Tags")),
            FixVersions: [],
            Iterations(fields, projectKey),
            tally.Issues,
            fields.Member("System.CreatedDate").Timestamp(),
            comments));
    }

    private static string Base(ImportConnection connection) => connection.SiteUrl.TrimEnd('/');

    private static string Scope(ImportConnection connection, string projectKey) =>
        $"{Base(connection)}/{Uri.EscapeDataString(projectKey)}";

    /// <summary>
    /// <c>Basic base64(":" + token)</c>: a colon and an empty user name is Azure DevOps' own spelling. A bearer token or an
    /// account name here is a 401.
    /// </summary>
    private static AuthenticationHeaderValue Authorization(ImportConnection connection) =>
        new("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($":{connection.ApiToken}")));

    private Task<JsonElement> GetAsync(ImportConnection connection, string url, CancellationToken cancellationToken) =>
        http.GetAsync(url, Authorization(connection), Unreadable, cancellationToken);

    /// <summary>
    /// Creation order, which every process has: a WIQL naming a rank field the project lacks is a 400. The name is quoted with
    /// its own quotes and backslashes stripped, so it cannot compose a WIQL fragment.
    /// </summary>
    private async Task<IReadOnlyList<string>> WorkItemIdsAsync(
        ImportConnection connection, string projectKey, CancellationToken cancellationToken)
    {
        var name = projectKey.Replace("'", string.Empty, StringComparison.Ordinal)
            .Replace("\\", string.Empty, StringComparison.Ordinal);
        var query = "SELECT [System.Id] FROM WorkItems WHERE [System.TeamProject] = "
            + $"'{name}' ORDER BY [System.CreatedDate] ASC";
        var url = $"{Scope(connection, projectKey)}/_apis/wit/wiql?api-version={ApiVersion}&$top={MaxIds}";
        var result = await http.PostAsync(
            url, Authorization(connection), JsonSerializer.Serialize(new { query }), Unreadable, cancellationToken);
        return
        [
            .. result.Member("workItems").Items()
                .Select(item => item.Member("id").Text())
                .Where(id => !string.IsNullOrWhiteSpace(id)),
        ];
    }

    /// <summary>One call per item that says it has comments, and none for the rest.</summary>
    private async Task<IReadOnlyList<SourceComment>> CommentsAsync(
        ImportConnection connection,
        string projectKey,
        JsonElement fields,
        string id,
        SnapshotTally tally,
        CancellationToken cancellationToken)
    {
        if (fields.Member("System.CommentCount").Number() <= 0)
        {
            return [];
        }

        var url = $"{Scope(connection, projectKey)}/_apis/wit/workItems/{Uri.EscapeDataString(id)}/comments"
            + $"?api-version={CommentsApiVersion}";
        var body = await GetAsync(connection, url, cancellationToken);
        var comments = new List<SourceComment>();
        foreach (var comment in body.Member("comments").Items())
        {
            var author = comment.Member("createdBy");
            Remember(author, tally);
            comments.Add(new SourceComment(
                author.Member("displayName").Text(),
                EmailOf(author),
                PlainText(comment.Member("text")) ?? string.Empty,
                comment.Member("createdDate").Timestamp()));
        }

        return comments;
    }

    /// <summary>
    /// The item's revision count, for the preview's total only; null when the source will not say, because a whole migration
    /// does not fail over a statistic.
    /// </summary>
    private async Task<int?> RevisionCountAsync(
        ImportConnection connection, string projectKey, string id, CancellationToken cancellationToken)
    {
        var url = $"{Scope(connection, projectKey)}/_apis/wit/workItems/{Uri.EscapeDataString(id)}/revisions"
            + $"?$top=0&api-version={ApiVersion}";
        try
        {
            return (await GetAsync(connection, url, cancellationToken)).Member("count").Number();
        }
        catch (Exception unreadable) when (unreadable is ImportSourceUnavailableException or ImportUrlRefusedException)
        {
            return null;
        }
    }

    private async Task<IReadOnlyDictionary<string, SourceFieldMeta>> FieldCatalogueAsync(
        ImportConnection connection, CancellationToken cancellationToken)
    {
        var catalogue = new Dictionary<string, SourceFieldMeta>(StringComparer.Ordinal);
        var body = await GetAsync(connection, $"{Base(connection)}/_apis/wit/fields?api-version={ApiVersion}", cancellationToken);
        foreach (var field in body.Member("value").Items())
        {
            var reference = field.Member("referenceName").Text();
            if (string.IsNullOrWhiteSpace(reference))
            {
                continue;
            }

            var type = field.Member("type").Text();
            catalogue[reference] = new SourceFieldMeta(
                field.Member("name").Text(),
                type.Length == 0 ? "unknown" : type,
                reference.StartsWith(CustomPrefix, StringComparison.Ordinal));
        }

        return catalogue;
    }

    /// <summary>The hierarchy's <c>System.Parent</c>, else the reverse link, which is the one that points at the parent.</summary>
    private static string? ParentKey(JsonElement item, JsonElement fields)
    {
        var parent = fields.Member("System.Parent").Number();
        if (parent > 0)
        {
            return parent.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        var link = item.Member("relations").Items()
            .FirstOrDefault(relation => relation.Member("rel").Text() == "System.LinkTypes.Hierarchy-Reverse");
        var tail = link.Member("url").Text().Split('/')[^1];
        return string.IsNullOrWhiteSpace(tail) ? null : tail;
    }

    private static List<string> Tags(JsonElement tags) =>
        [.. tags.Text().Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)];

    /// <summary>The iteration path's last segment is the sprint; a path that is only the project is no sprint.</summary>
    private static List<string> Iterations(JsonElement fields, string projectKey)
    {
        var path = fields.Member("System.IterationPath").Text();
        if (string.IsNullOrWhiteSpace(path) || path == projectKey)
        {
            return [];
        }

        var leaf = path.Split('\\')[^1].Trim();
        return leaf.Length == 0 || leaf == projectKey ? [] : [leaf];
    }

    /// <summary><c>Task</c> is the leaf of the Agile, Scrum and CMMI processes alike; there is no sub-task flag to read.</summary>
    private static bool IsLeaf(string typeName) => string.Equals(typeName.Trim(), "task", StringComparison.OrdinalIgnoreCase);

    private static void CountFieldValues(JsonElement fields, SnapshotTally tally)
    {
        foreach (var field in fields.Members())
        {
            if (!ImportedFields.Contains(field.Name)
                && !Bookkeeping.Contains(field.Name)
                && !LevelSlice().IsMatch(field.Name)
                && !field.Value.HoldsNothing())
            {
                tally.FieldValue(field.Name);
            }
        }
    }

    /// <summary>The HTML of a description or comment as text; its formatting is lost.</summary>
    private static string? PlainText(JsonElement node)
    {
        var text = Tag().Replace(LineEnd().Replace(node.Text(), "\n"), string.Empty)
            .Replace("&nbsp;", " ", StringComparison.Ordinal)
            .Replace("&lt;", "<", StringComparison.Ordinal)
            .Replace("&gt;", ">", StringComparison.Ordinal)
            .Replace("&quot;", "\"", StringComparison.Ordinal)
            .Replace("&#39;", "'", StringComparison.Ordinal)
            // Last, so "&amp;lt;" does not become a tag after the tags were stripped.
            .Replace("&amp;", "&", StringComparison.Ordinal)
            .Trim();
        return text.Length == 0 ? null : text;
    }

    /// <summary><c>uniqueName</c> is the address on a hosted organization and <c>DOMAIN\user</c> on a server: no <c>@</c>, no address.</summary>
    private static string? EmailOf(JsonElement person)
    {
        var unique = person.Member("uniqueName").Text();
        return unique.Contains('@', StringComparison.Ordinal) ? unique : null;
    }

    private static void Remember(JsonElement person, SnapshotTally tally) =>
        tally.Person(person.Member("displayName").Text(), EmailOf(person));

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "Azure DevOps would not give the revision count of {Count} work items; the preview's history total leaves them out")]
    private partial void LogUnreadableHistories(int count);

    /// <summary>Area and iteration paths sliced one field per depth: the path itself is already reported.</summary>
    [GeneratedRegex(@"^System\.(AreaLevel|IterationLevel)[0-9]+\z")]
    private static partial Regex LevelSlice();

    [GeneratedRegex(@"<br\s*/?>|</p>|</div>|</li>", RegexOptions.IgnoreCase)]
    private static partial Regex LineEnd();

    [GeneratedRegex("<[^>]*>")]
    private static partial Regex Tag();
}

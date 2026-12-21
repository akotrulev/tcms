using System.Text.Json;
using System.Text.Json.Serialization;
using Npgsql;

namespace Tcms.IntegrationTests.Acceptance.PullRequests;

/// <summary>A row of <c>issue_pull_request</c> as stored.</summary>
public sealed record StoredLink(
    string Url,
    string RepositoryName,
    int Number,
    string Title,
    string BaseBranch,
    string AuthorLogin,
    string State,
    bool Delivers,
    bool IntoDefault,
    bool FromFork,
    bool MergeHeld,
    DateTimeOffset GithubUpdatedAt);

/// <summary>A row of <c>github_connection</c> as stored: the secret only as the sealed bytes it is.</summary>
public sealed record StoredConnection(
    Guid Id, Guid ProjectId, byte[] Sealed, string? FullName, DateTimeOffset? LastDeliveryAt, DateTimeOffset? LastRefusedAt);

/// <summary>An outbox row of the event the receiver writes.</summary>
public sealed record QueuedEvent(string Status, string Payload);

/// <summary>An <c>audit_event</c> row: who acted, through which token, and its <c>changes</c> as text.</summary>
public sealed record StoredAuditEntry(string Action, Guid? ActorUserId, Guid? ActorTokenId, string Changes);

/// <summary>The event of plan §2, read leniently: a test names only the members it asserts.</summary>
public sealed record QueuedPullRequestEvent
{
    [JsonPropertyName("repository")]
    public string Repository { get; init; } = string.Empty;

    [JsonPropertyName("number")]
    public int Number { get; init; }

    [JsonPropertyName("url")]
    public string Url { get; init; } = string.Empty;

    [JsonPropertyName("title")]
    public string Title { get; init; } = string.Empty;

    [JsonPropertyName("baseBranch")]
    public string BaseBranch { get; init; } = string.Empty;

    [JsonPropertyName("intoDefaultBranch")]
    public bool IntoDefaultBranch { get; init; }

    [JsonPropertyName("fromFork")]
    public bool FromFork { get; init; }

    [JsonPropertyName("authorLogin")]
    public string AuthorLogin { get; init; } = string.Empty;

    [JsonPropertyName("state")]
    public string State { get; init; } = string.Empty;

    [JsonPropertyName("updatedAt")]
    public DateTimeOffset UpdatedAt { get; init; }

    [JsonPropertyName("references")]
    public IReadOnlyList<QueuedReference> References { get; init; } = [];

    public static QueuedPullRequestEvent Read(QueuedEvent row) =>
        JsonSerializer.Deserialize<QueuedPullRequestEvent>(row.Payload, new JsonSerializerOptions(JsonSerializerDefaults.Web))
        ?? throw new InvalidOperationException($"outbox payload is JSON null: {row.Payload}");
}

public sealed record QueuedReference(
    [property: JsonPropertyName("issueKey")] string IssueKey,
    [property: JsonPropertyName("delivers")] bool Delivers);

/// <summary>
/// Rows plan 038 adds, as <c>tcms_owner</c> with the company set: the stored links, the connection and its lookup row, the queued events, the
/// audit entries of an action and what a release or stack is called.
/// </summary>
public sealed class PullRequestProbe(string ownerConnectionString)
{
    public const string EventType = "integration.pull_request_changed";

    public Task<IReadOnlyList<StoredLink>> LinksAsync(Guid companyId, string issueKey, CancellationToken cancellationToken) =>
        QueryAsync(
            companyId,
            """
            SELECT p.url, p.repository_name, p.number, p.title, p.base_branch, p.author_login, p.state, p.delivers, p.into_default,
                   p.from_fork, p.merge_held, p.github_updated_at
              FROM issue_pull_request p JOIN issue i ON i.id = p.issue_id WHERE i.issue_key = @key ORDER BY p.url
            """,
            reader => new StoredLink(
                reader.GetString(0),
                reader.GetString(1),
                reader.GetInt32(2),
                reader.GetString(3),
                reader.GetString(4),
                reader.GetString(5),
                reader.GetString(6),
                reader.GetBoolean(7),
                reader.GetBoolean(8),
                reader.GetBoolean(9),
                reader.GetBoolean(10),
                reader.GetFieldValue<DateTimeOffset>(11)),
            cancellationToken,
            ("key", issueKey));

    public async Task<long> LinkCountAsync(Guid companyId, CancellationToken cancellationToken) =>
        (await QueryAsync(companyId, "SELECT count(*) FROM issue_pull_request", reader => reader.GetInt64(0), cancellationToken))[0];

    public async Task<StoredConnection?> ConnectionAsync(Guid companyId, Guid repositoryId, CancellationToken cancellationToken) =>
        (await QueryAsync(
            companyId,
            """
            SELECT id, project_id, secret, repository_full_name, last_delivery_at, last_refused_at
              FROM github_connection WHERE repository_id = @repository
            """,
            reader => new StoredConnection(
                reader.GetGuid(0),
                reader.GetGuid(1),
                reader.GetFieldValue<byte[]>(2),
                reader.IsDBNull(3) ? null : reader.GetString(3),
                reader.IsDBNull(4) ? null : reader.GetFieldValue<DateTimeOffset>(4),
                reader.IsDBNull(5) ? null : reader.GetFieldValue<DateTimeOffset>(5)),
            cancellationToken,
            ("repository", repositoryId))).SingleOrDefault();

    public async Task<long> ConnectionCountAsync(Guid companyId, CancellationToken cancellationToken) =>
        (await QueryAsync(companyId, "SELECT count(*) FROM github_connection", reader => reader.GetInt64(0), cancellationToken))[0];

    /// <summary>The company the instance-level lookup names for the hook, or none.</summary>
    public async Task<Guid?> LookupAsync(Guid companyId, Guid hookId, CancellationToken cancellationToken) =>
        (await QueryAsync(
            companyId,
            "SELECT company_id FROM github_hook_lookup WHERE hook_id = @hook",
            reader => (Guid?)reader.GetGuid(0),
            cancellationToken,
            ("hook", hookId))).SingleOrDefault();

    public Task<IReadOnlyList<string>> LookupColumnsAsync(Guid companyId, CancellationToken cancellationToken) =>
        QueryAsync(
            companyId,
            "SELECT column_name FROM information_schema.columns WHERE table_name = 'github_hook_lookup' ORDER BY column_name",
            reader => reader.GetString(0),
            cancellationToken);

    public Task<IReadOnlyList<QueuedEvent>> QueuedAsync(Guid companyId, CancellationToken cancellationToken) =>
        QueryAsync(
            companyId,
            "SELECT status, payload::text FROM outbox WHERE event_type = @type ORDER BY created_at, id",
            reader => new QueuedEvent(reader.GetString(0), reader.GetString(1)),
            cancellationToken,
            ("type", EventType));

    public Task<IReadOnlyList<StoredAuditEntry>> AuditAsync(Guid companyId, Guid projectId, CancellationToken cancellationToken) =>
        QueryAsync(
            companyId,
            """
            SELECT action, actor_user_id, actor_token_id, changes::text FROM audit_event
             WHERE project_id = @project ORDER BY occurred_at, xmin::text::bigint
            """,
            reader => new StoredAuditEntry(
                reader.GetString(0),
                reader.IsDBNull(1) ? null : reader.GetGuid(1),
                reader.IsDBNull(2) ? null : reader.GetGuid(2),
                reader.IsDBNull(3) ? string.Empty : reader.GetString(3)),
            cancellationToken,
            ("project", projectId));

    public async Task<string> ReleaseVersionAsync(Guid companyId, Guid releaseId, CancellationToken cancellationToken) =>
        (await QueryAsync(
            companyId, "SELECT version FROM release WHERE id = @release", reader => reader.GetString(0), cancellationToken, ("release", releaseId)))[0];

    private async Task<IReadOnlyList<T>> QueryAsync<T>(
        Guid companyId, string sql, Func<NpgsqlDataReader, T> read, CancellationToken cancellationToken, params (string Name, object? Value)[] parameters)
    {
        await using var transaction = await Harness.CompanyTransaction.BeginAsync(ownerConnectionString, companyId, cancellationToken);
        return await transaction.QueryAsync(sql, read, cancellationToken, parameters);
    }
}

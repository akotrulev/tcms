using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Sorting;

/// <summary>An <c>audit_event</c> row about one issue.</summary>
public sealed record ApplyAudit(string Action, Guid? ActorUserId, Guid? ActorTokenId, string Changes);

/// <summary>
/// The issue rows a sorting test stages or reads past the API, as the database's superuser. Staging the wait by SQL keeps a test
/// of <c>take</c> and <c>apply</c> independent of the create and edit hooks, which plan 040 B4 builds.
/// </summary>
public sealed class ApplyProbe(string superuserConnectionString, Guid companyId)
{
    private static readonly DateTimeOffset FirstWait = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private readonly AssistProbe database = new(superuserConnectionString);

    /// <summary>The issue waits since <paramref name="minute"/> minutes past a fixed past instant: the lower, the longer.</summary>
    public Task WaitingAsync(string key, int minute, CancellationToken cancellationToken) =>
        database.ExecuteAsync(
            "UPDATE issue SET sort_requested_at = @at, sort_attempts = 0 WHERE company_id = @company AND issue_key = @key",
            cancellationToken,
            ("at", FirstWait.AddMinutes(minute)),
            ("company", companyId),
            ("key", key));

    public Task NothingWaitsAsync(CancellationToken cancellationToken) =>
        database.ExecuteAsync(
            "UPDATE issue SET sort_requested_at = NULL, sort_attempts = 0 WHERE company_id = @company",
            cancellationToken,
            ("company", companyId));

    public Task MergeWaitingForStackAsync(string key, CancellationToken cancellationToken) =>
        database.ExecuteAsync(
            "UPDATE issue SET merge_waiting = 'NEEDS_STACK' WHERE company_id = @company AND issue_key = @key",
            cancellationToken,
            ("company", companyId),
            ("key", key));

    /// <summary>A merged pull request that delivers the issue, as a delivery would have left it.</summary>
    public Task DeliveringPullRequestAsync(string key, string title, CancellationToken cancellationToken) =>
        database.ExecuteAsync(
            """
            INSERT INTO issue_pull_request (id, company_id, project_id, issue_id, url, repository_name, number, title,
                                            base_branch, author_login, state, delivers, into_default, from_fork, github_updated_at)
            SELECT gen_random_uuid(), company_id, project_id, id, 'https://github.example.test/acme/shop/pull/7', 'acme/shop', 7, @title,
                   'main', 'dev', 'MERGED', true, true, false, now()
              FROM issue WHERE company_id = @company AND issue_key = @key
            """,
            cancellationToken,
            ("title", title),
            ("company", companyId),
            ("key", key));

    /// <summary>The audit rows about the issue.</summary>
    public async Task<IReadOnlyList<ApplyAudit>> HistoryAsync(string key, CancellationToken cancellationToken)
    {
        var rows = await database.RowsAsync(
            """
            SELECT a.action, a.actor_user_id, a.actor_token_id, a.changes::text AS changes
              FROM audit_event a JOIN issue i ON i.id = ANY(a.target_ids)
             WHERE i.company_id = @company AND i.issue_key = @key
            """,
            cancellationToken,
            ("company", companyId),
            ("key", key));
        return rows
            .Select(row => new ApplyAudit(
                (string)row["action"]!,
                (Guid?)row["actor_user_id"],
                (Guid?)row["actor_token_id"],
                (string?)row["changes"] ?? string.Empty))
            .ToList();
    }
}

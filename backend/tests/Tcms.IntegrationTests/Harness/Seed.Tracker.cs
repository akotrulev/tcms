namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// <c>tracker_binding</c> rows written past the API (plan 029 Q2): the issue-link tests need a binding to resolve and to take away, and
/// the module that writes bindings is not the one under test. The route tests (Q3) add identities and ledger rows the same way:
/// their secret bytes are noise, so a test that uses one asks nothing that would decrypt it.
/// </summary>
public sealed partial class Seed
{
    /// <summary>An enabled Jira Cloud binding of <paramref name="projectId"/> to <paramref name="baseUrl"/>.</summary>
    public async Task<Guid> TrackerBindingAsync(Guid companyId, Guid projectId, string baseUrl, CancellationToken cancellationToken)
    {
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO tracker_binding (id, company_id, project_id, provider, base_url, external_project, config, is_default, enabled)
            VALUES (@id, @company, @project, 'JIRA_CLOUD', @url, 'PAY', '{}'::jsonb, false, true)
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("project", projectId),
            ("url", baseUrl));
        return id;
    }

    public Task DeleteTrackerBindingAsync(Guid companyId, Guid bindingId, CancellationToken cancellationToken) =>
        InCompanyAsync(companyId, "DELETE FROM tracker_binding WHERE id = @id", cancellationToken, ("id", bindingId));

    /// <summary>An enabled binding as <paramref name="row"/> states it.</summary>
    public async Task<Guid> TrackerBindingAsync(Guid companyId, Guid projectId, TrackerBindingRow row, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(row);
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO tracker_binding (id, company_id, project_id, provider, base_url, external_project, config, is_default, enabled)
            VALUES (@id, @company, @project, @provider, @url, @external, '{}'::jsonb, @default, true)
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("project", projectId),
            ("provider", row.Provider),
            ("url", row.BaseUrl),
            ("external", row.ExternalProject),
            ("default", row.IsDefault));
        return id;
    }

    /// <summary>
    /// <paramref name="userId"/>'s connection to <paramref name="baseUrl"/>, its hint <paramref name="secretHint"/> and its secret
    /// random bytes: enough for every read that does not open the credential.
    /// </summary>
    public async Task<Guid> TrackerIdentityAsync(
        Guid companyId, Guid userId, string baseUrl, string secretHint, CancellationToken cancellationToken)
    {
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO tracker_identity (id, company_id, user_id, provider, base_url, secret, secret_hint, account_id)
            VALUES (@id, @company, @user, 'JIRA_CLOUD', @url, @secret, @hint, 'seeded@example.test')
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("user", userId),
            ("url", baseUrl),
            ("secret", System.Security.Cryptography.RandomNumberGenerator.GetBytes(48)),
            ("hint", secretHint));
        return id;
    }

    /// <summary>A filing that reached the tracker and is recorded <c>CREATED</c> under <paramref name="row"/>'s key — what a replay answers from.</summary>
    public async Task<Guid> TrackerIssueCreationAsync(
        Guid companyId, Guid projectId, TrackerIssueCreationRow row, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(row);
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO tracker_issue_creation
                   (id, company_id, project_id, binding_id, user_id, status, provider, external_id, external_key, url, idempotency_key, completed_at)
            VALUES (@id, @company, @project, @binding, @user, 'CREATED', 'JIRA_CLOUD', @externalId, @externalKey, @url, @key, now())
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("project", projectId),
            ("binding", row.BindingId),
            ("user", row.UserId),
            ("externalId", row.ExternalId),
            ("externalKey", row.ExternalKey),
            ("url", row.Url),
            ("key", row.IdempotencyKey));
        return id;
    }
}

/// <summary>A <c>tracker_binding</c> row: its provider, host, project over there and whether it is the default.</summary>
public sealed record TrackerBindingRow(string Provider, string BaseUrl, string ExternalProject, bool IsDefault);

/// <summary>A <c>CREATED</c> row of the filing ledger.</summary>
public sealed record TrackerIssueCreationRow(
    Guid BindingId, Guid UserId, string ExternalId, string ExternalKey, string Url, string IdempotencyKey);

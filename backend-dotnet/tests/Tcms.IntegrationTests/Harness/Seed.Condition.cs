namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The rows the condition, proposal and attachment tests stand on beyond the suite and case seeds (plan 027 Q6): the stored usage count a library entry still
/// carries, a retirement and a detached suite attachment mid-test, an agent's API token scoped to one project, a documentation page soft-deleted past the API, and
/// an outbox row made due again. Each writes as <c>tcms_owner</c> with the company set.
/// </summary>
public sealed partial class Seed
{
    /// <summary>
    /// <paramref name="conditionId"/>'s stored <c>usage_count</c> set to <paramref name="count"/>: the column is no longer served, and a fixture that sets it to
    /// disagree with the real attachments is what makes a regression to reading it fail instead of merely looking alphabetical.
    /// </summary>
    public Task ConditionStoredUsageAsync(Guid companyId, Guid conditionId, int count, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE condition SET usage_count = @count WHERE id = @condition",
            cancellationToken,
            ("count", count),
            ("condition", conditionId));

    /// <summary>Retires <paramref name="conditionId"/> mid-test: a soft delete, which is all retirement is.</summary>
    public Task ConditionRetiredAsync(Guid companyId, Guid conditionId, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE condition SET deleted_at = now() WHERE id = @condition",
            cancellationToken,
            ("condition", conditionId));

    /// <summary>Detaches the suite attachment <paramref name="suiteConditionId"/>, which takes every opt-out against it with it.</summary>
    public Task SuiteConditionDeletedAsync(Guid companyId, Guid suiteConditionId, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "DELETE FROM suite_condition WHERE id = @attachment",
            cancellationToken,
            ("attachment", suiteConditionId));

    /// <summary>
    /// A live agent credential owned by <paramref name="ownerId"/> carrying the <c>Agent</c> role on <paramref name="projectId"/> alone: the role holds
    /// <c>case:create</c>, which is the point, because the refusal under test is not a permission.
    /// </summary>
    /// <returns>The credential's bearer secret.</returns>
    public async Task<string> AgentCredentialAsync(Guid companyId, Guid ownerId, Guid projectId, CancellationToken cancellationToken)
    {
        var secret = SecretMint.ApiToken();
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO api_token (id, company_id, name, owner_id, role_id, project_id, token_prefix)
            VALUES (@id, @company, @name, @owner, @role, @project, @prefix);
            INSERT INTO api_token_lookup (token_hash, token_id, company_id) VALUES (@hash, @id, @company);
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("name", $"agent {id:N}"),
            ("owner", ownerId),
            ("role", RoleIds.Agent),
            ("project", projectId),
            ("prefix", secret.Prefix),
            ("hash", secret.Hash));
        return secret.Secret;
    }

    /// <summary>Soft-deletes the page as the delete endpoint does: it stops being live and its blocks stay.</summary>
    public Task DocPageDeletedAsync(Guid companyId, Guid pageId, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE doc_page SET deleted_at = now() WHERE id = @page",
            cancellationToken,
            ("page", pageId));

    /// <summary>
    /// Puts every <paramref name="eventType"/> outbox row of the company back to <c>PENDING</c> and due since the epoch, so it is due on a fake clock too: the redelivery a crashed settle produces.
    /// </summary>
    public Task OutboxRequeuedAsync(Guid companyId, string eventType, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE outbox SET status = 'PENDING', next_attempt_at = to_timestamp(0) WHERE event_type = @type",
            cancellationToken,
            ("type", eventType));
}

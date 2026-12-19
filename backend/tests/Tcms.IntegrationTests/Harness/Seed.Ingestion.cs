namespace Tcms.IntegrationTests.Harness;

/// <summary>The ingestion states no request produces (plan 028 Q5).</summary>
public sealed partial class Seed
{
    /// <summary>
    /// A completed JUnit job written by hand: no stored upload and no payload, as every row was before uploads were kept. With no
    /// <paramref name="createdAt"/> it is created now.
    /// </summary>
    public async Task<Guid> IngestionJobAsync(
        Guid companyId, Guid projectId, Guid id, string idempotencyKey, DateTimeOffset? createdAt, CancellationToken cancellationToken)
    {
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO ingestion_job
                (id, company_id, project_id, format, idempotency_key, status, matched_count, unmatched_count, created_at)
            VALUES (@id, @company, @project, 'JUNIT', @key, 'COMPLETED', 0, 0, COALESCE(CAST(@at AS timestamptz), now()))
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("project", projectId),
            ("key", idempotencyKey),
            ("at", (object?)createdAt?.ToUniversalTime() ?? DBNull.Value));
        return id;
    }

    /// <summary>The run ended, its results frozen.</summary>
    public Task RunCompletedAsync(Guid companyId, Guid runId, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId, "UPDATE test_run SET status = 'COMPLETED' WHERE id = @run", cancellationToken, ("run", runId));

    /// <summary>
    /// A live CI credential bound to <paramref name="projectId"/>, called <paramref name="name"/>: the token row and the lookup row
    /// the server finds <paramref name="secret"/> by.
    /// </summary>
    public async Task<Guid> ProjectApiTokenAsync(
        Guid companyId, Guid ownerId, Guid roleId, Guid projectId, string name, MintedSecret secret, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(secret);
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
            ("name", name),
            ("owner", ownerId),
            ("role", roleId),
            ("project", projectId),
            ("prefix", secret.Prefix),
            ("hash", secret.Hash));
        return id;
    }
}

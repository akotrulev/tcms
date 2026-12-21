namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// An <c>ai_job</c> row as a test stages it. The instants have no default on purpose: the column default is the database's
/// clock, which is not the host's.
/// </summary>
public sealed record AiJobRow
{
    public required DateTimeOffset CreatedAt { get; init; }

    public required DateTimeOffset NextAttemptAt { get; init; }

    public string Kind { get; init; } = "agent.check";

    public string Status { get; init; } = "PENDING";

    public bool Unattended { get; init; } = true;

    public Guid? RequestedBy { get; init; }

    public string? Payer { get; init; }

    public long InputTokens { get; init; }

    public long OutputTokens { get; init; }

    public DateOnly? ServerAgentTokensMonth { get; init; }

    public int Attempts { get; init; }

    public DateTimeOffset? LeaseUntil { get; init; }

    public string? ErrorCode { get; init; }
}

/// <summary>AI work written past the API (plan 039 Q1): nothing in F6 enqueues any kind but <c>agent.check</c>.</summary>
public sealed partial class Seed
{
    public async Task<Guid> AiJobAsync(Guid companyId, Guid projectId, AiJobRow row, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(row);
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO ai_job (id, company_id, project_id, kind, title, status, unattended, requested_by, payer, input_tokens,
                                output_tokens, server_agent_tokens_month, attempts, next_attempt_at, lease_until, error_code, created_at)
            VALUES (@id, @company, @project, @kind, 'Seeded work', @status, @unattended, @requested, @payer, @input,
                    @output, @month, @attempts, @next, @lease, @error, @created)
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("project", projectId),
            ("kind", row.Kind),
            ("status", row.Status),
            ("unattended", row.Unattended),
            ("requested", (object?)row.RequestedBy ?? DBNull.Value),
            ("payer", (object?)row.Payer ?? DBNull.Value),
            ("input", row.InputTokens),
            ("output", row.OutputTokens),
            ("month", (object?)row.ServerAgentTokensMonth ?? DBNull.Value),
            ("attempts", row.Attempts),
            ("next", row.NextAttemptAt.ToUniversalTime()),
            ("lease", (object?)row.LeaseUntil?.ToUniversalTime() ?? DBNull.Value),
            ("error", (object?)row.ErrorCode ?? DBNull.Value),
            ("created", row.CreatedAt.ToUniversalTime()));
        return id;
    }

    /// <summary>The server agent's key, recorded as refused by the vendor at <paramref name="at"/>.</summary>
    public Task ServerAgentRefusedAsync(Guid companyId, Guid projectId, DateTimeOffset at, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE server_agent SET key_refused_at = @at, key_refused_code = 'byo_key_rejected' WHERE project_id = @project",
            cancellationToken,
            ("at", at.ToUniversalTime()),
            ("project", projectId));
}

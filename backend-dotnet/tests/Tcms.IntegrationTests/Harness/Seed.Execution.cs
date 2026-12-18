namespace Tcms.IntegrationTests.Harness;

/// <summary>An outbox row as a producer leaves it: what it is about, its payload as JSON text and when it falls due.</summary>
public sealed record OutboxEvent(string AggregateType, string EventType, string Payload, DateTimeOffset DueAt);

/// <summary>The states of runs, executions and their neighbours that the execution tests start from (plan 028 Q3).</summary>
public sealed partial class Seed
{
    public Task PlanCriteriaAsync(Guid companyId, Guid planId, string entryCriteria, string exitCriteria, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE test_plan SET entry_criteria = CAST(@entry AS jsonb), exit_criteria = CAST(@exit AS jsonb) WHERE id = @plan",
            cancellationToken,
            ("entry", entryCriteria),
            ("exit", exitCriteria),
            ("plan", planId));

    /// <summary>A run under way on <paramref name="releaseVersion"/>, started now.</summary>
    public Task RunStartedAsync(Guid companyId, Guid runId, string? releaseVersion, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            """
            UPDATE test_run SET status = 'IN_PROGRESS', release_version = CAST(@release AS text), build_number = '4471', started_at = now()
             WHERE id = @run
            """,
            cancellationToken,
            ("release", (object?)releaseVersion ?? DBNull.Value),
            ("run", runId));

    /// <summary>A run nobody has recorded anything in: <c>NOT_STARTED</c> with no start, on <paramref name="releaseVersion"/>.</summary>
    public Task RunPendingAsync(Guid companyId, Guid runId, string releaseVersion, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE test_run SET release_version = @release, build_number = '4471' WHERE id = @run",
            cancellationToken,
            ("release", releaseVersion),
            ("run", runId));

    /// <summary>The release an execution belongs to, and its verdict, executed now, when <paramref name="statusId"/> is given.</summary>
    public Task ExecutionResultAsync(Guid companyId, Guid executionId, Guid? statusId, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            """
            UPDATE test_execution
               SET release_version = '4.3.0', status_id = CAST(@status AS uuid),
                   executed_at = CASE WHEN CAST(@status AS uuid) IS NULL THEN NULL ELSE now() END
             WHERE id = @execution
            """,
            cancellationToken,
            ("status", (object?)statusId ?? DBNull.Value),
            ("execution", executionId));

    /// <summary>Takes the author off a piece of evidence, which no request can: every upload records its caller.</summary>
    public Task EvidenceUnattributedAsync(Guid companyId, Guid evidenceId, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE evidence SET created_by = NULL WHERE id = @evidence",
            cancellationToken,
            ("evidence", evidenceId));

    /// <summary>A <c>JIRA_CLOUD</c> binding of the project, written past <c>integration</c>'s service, as the Java test wrote it.</summary>
    public async Task<Guid> TrackerBindingAsync(Guid companyId, Guid projectId, CancellationToken cancellationToken)
    {
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO tracker_binding (id, company_id, project_id, provider, base_url, external_project, config, is_default, enabled)
            VALUES (@id, @company, @project, 'JIRA_CLOUD', 'https://acme.atlassian.net', 'PAY', '{}'::jsonb, false, true)
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("project", projectId));
        return id;
    }

    /// <summary>A PENDING outbox row, about an aggregate of its own.</summary>
    public async Task<Guid> OutboxEventAsync(Guid companyId, OutboxEvent row, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(row);
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO outbox (id, company_id, aggregate_type, aggregate_id, event_type, payload, next_attempt_at)
            VALUES (@id, @company, @aggregate, @subject, @type, CAST(@payload AS jsonb), @due)
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("aggregate", row.AggregateType),
            ("subject", ids.NewId()),
            ("type", row.EventType),
            ("payload", row.Payload),
            ("due", row.DueAt.ToUniversalTime()));
        return id;
    }
}

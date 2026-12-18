using Tcms.Http;

namespace Tcms.IntegrationTests.Harness;

/// <summary>The two <c>reporting</c> rollups whose age the freshness line reads.</summary>
public enum RollupTable
{
    SuiteRunSummary,
    PlanSnapshot,
}

/// <summary>
/// What the statistics, history and rollup tests arrange past the API (plan 028 Q4): a second configuration, verdicts and
/// versions moved in time, a withdrawn run, exit criteria with labels, and <c>reporting</c>'s rows. Results are recorded through
/// the endpoint and then moved, as the Java tests did: runs recorded inside one test land microseconds apart, which would make
/// every ordering assertion a race.
/// </summary>
public sealed partial class Seed
{
    /// <summary>A configuration of the project that is not its default.</summary>
    public async Task<Guid> ConfigurationAsync(
        Guid companyId, Guid projectId, string name, string attributesJson, CancellationToken cancellationToken)
    {
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO configuration (id, company_id, project_id, name, is_default, attributes)
            VALUES (@id, @company, @project, @name, false, CAST(@attributes AS jsonb))
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("project", projectId),
            ("name", name),
            ("attributes", attributesJson));
        return id;
    }

    /// <summary>The plan's exit criteria, replaced by the JSON array given.</summary>
    public Task PlanExitCriteriaAsync(Guid companyId, Guid planId, string criteriaJson, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE test_plan SET exit_criteria = CAST(@criteria AS jsonb) WHERE id = @plan",
            cancellationToken,
            ("criteria", criteriaJson),
            ("plan", planId));

    /// <summary>Moves a run's recorded verdicts to <paramref name="at"/>; a row with no verdict keeps having no time.</summary>
    public Task RunExecutedAtAsync(Guid companyId, Guid runId, DateTimeOffset at, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE test_execution SET executed_at = @at WHERE run_id = @run AND executed_at IS NOT NULL",
            cancellationToken,
            ("at", at.ToUniversalTime()),
            ("run", runId));

    /// <summary>Moves every recorded verdict of the company to <paramref name="at"/>.</summary>
    public Task ExecutionsExecutedAtAsync(Guid companyId, DateTimeOffset at, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE test_execution SET executed_at = @at WHERE executed_at IS NOT NULL",
            cancellationToken,
            ("at", at.ToUniversalTime()));

    public Task RunCreatedAtAsync(Guid companyId, Guid runId, DateTimeOffset at, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE test_run SET created_at = @at WHERE id = @run",
            cancellationToken,
            ("at", at.ToUniversalTime()),
            ("run", runId));

    /// <summary>Withdraws a run: a soft delete, so its executions stay.</summary>
    public Task SoftDeleteRunAsync(Guid companyId, Guid runId, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE test_run SET deleted_at = now() WHERE id = @run",
            cancellationToken,
            ("run", runId));

    public Task CaseVersionCreatedAtAsync(
        Guid companyId, Guid caseId, int versionNo, DateTimeOffset at, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE test_case_version SET created_at = @at WHERE case_id = @case AND version_no = @no",
            cancellationToken,
            ("at", at.ToUniversalTime()),
            ("case", caseId),
            ("no", versionNo));

    /// <summary>Moves every composition the suite has recorded so far.</summary>
    public Task SuiteVersionsCreatedAtAsync(Guid companyId, Guid suiteId, DateTimeOffset at, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE suite_version SET created_at = @at WHERE suite_id = @suite",
            cancellationToken,
            ("at", at.ToUniversalTime()),
            ("suite", suiteId));

    /// <summary>Moves the suite's newest composition alone.</summary>
    public Task NewestSuiteVersionCreatedAtAsync(Guid companyId, Guid suiteId, DateTimeOffset at, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            """
            UPDATE suite_version SET created_at = @at
             WHERE suite_id = @suite AND version_no = (SELECT max(v.version_no) FROM suite_version v WHERE v.suite_id = @suite)
            """,
            cancellationToken,
            ("at", at.ToUniversalTime()),
            ("suite", suiteId));

    /// <summary>The verdict of an execution and when it was given; both null leaves the row unrecorded.</summary>
    public Task ExecutionVerdictAsync(
        Guid companyId, Guid executionId, Guid? statusId, DateTimeOffset? executedAt, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE test_execution SET status_id = CAST(@status AS uuid), executed_at = CAST(@at AS timestamptz) WHERE id = @execution",
            cancellationToken,
            ("status", (object?)statusId ?? DBNull.Value),
            ("at", (object?)executedAt?.ToUniversalTime() ?? DBNull.Value),
            ("execution", executionId));

    /// <summary>One <c>execution_fact</c> row per release, each keyed by <see cref="ReleaseSortKey.Of"/>, the writer's own function.</summary>
    public async Task ExecutionFactsAsync(Guid companyId, IReadOnlyList<string> releaseVersions, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(releaseVersions);
        foreach (var release in releaseVersions)
        {
            await ExecutionFactAsync(companyId, ids.NewId(), release, ReleaseSortKey.Of(release)!, cancellationToken);
        }
    }

    // The table has no foreign keys, so every id but the company's is made up.
    private Task ExecutionFactAsync(
        Guid companyId, Guid projectId, string releaseVersion, string releaseSortKey, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            """
            INSERT INTO execution_fact
                (execution_id, company_id, project_id, case_id, case_version_id, suite_id, suite_path, run_id, configuration_id,
                 release_version, release_sort_key, status_kind, counts_as_pass, automation_status, source, executed_at)
            VALUES (@id, @company, @project, @case, @version, @suite, 's1'::ltree, @run, @configuration,
                    @release, @key, 'PASSED', true, 'MANUAL', 'MANUAL', now())
            """,
            cancellationToken,
            ("id", ids.NewId()),
            ("company", companyId),
            ("project", projectId),
            ("case", ids.NewId()),
            ("version", ids.NewId()),
            ("suite", ids.NewId()),
            ("run", ids.NewId()),
            ("configuration", ids.NewId()),
            ("release", releaseVersion),
            ("key", releaseSortKey));

    /// <summary>Every row of the company's rollup stamped <paramref name="newer"/>, then exactly one of them <paramref name="older"/>.</summary>
    public async Task RollupUpdatedAtAsync(
        Guid companyId, RollupTable table, DateTimeOffset older, DateTimeOffset newer, CancellationToken cancellationToken)
    {
        var name = RollupProbe.TableName(table);
        await InCompanyAsync(companyId, $"UPDATE {name} SET updated_at = @at", cancellationToken, ("at", newer.ToUniversalTime()));
        await InCompanyAsync(
            companyId,
            $"UPDATE {name} SET updated_at = @at WHERE ctid = (SELECT ctid FROM {name} LIMIT 1)",
            cancellationToken,
            ("at", older.ToUniversalTime()));
    }
}

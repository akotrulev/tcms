namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The rows a release's figures read and no operation writes in one step: a result posted with a stack's name, a verdict of a
/// release's testing and the must-test mark.
/// </summary>
public sealed partial class Seed
{
    /// <summary>
    /// One result against release <paramref name="version"/> in a run that names <paramref name="stackName"/>, as CI posts it: the
    /// <c>test_run</c> and its <c>execution_fact</c> row. <see cref="ReleaseResultRowAsync"/> is the result that names no stack.
    /// </summary>
    public Task StackResultRowAsync(
        Guid companyId,
        Guid projectId,
        Guid caseId,
        string version,
        string stackName,
        string statusKind,
        DateTimeOffset executedAt,
        CancellationToken cancellationToken)
    {
        var run = ids.NewId();
        return InCompanyAsync(
            companyId,
            """
            INSERT INTO test_run (id, company_id, project_id, key, key_seq, name, status, source, configuration_id,
                                  release_version, release_stack)
            VALUES (@run, @company, @project, @key, 1, 'Release figures run', 'COMPLETED', 'INGESTED',
                    (SELECT c.id FROM configuration c WHERE c.project_id = @project LIMIT 1), @release, @stack);
            INSERT INTO execution_fact (execution_id, company_id, project_id, case_id, case_version_id, run_id, configuration_id,
                                        release_version, status_kind, counts_as_pass, automation_status, source, executed_at)
            VALUES (@id, @company, @project, @case, @caseVersion, @run, @configuration,
                    @release, @kind, @pass, 'AUTOMATED', 'CI', @at)
            """,
            cancellationToken,
            ("run", run),
            ("key", $"RUN-{run:N}"),
            ("id", ids.NewId()),
            ("company", companyId),
            ("project", projectId),
            ("case", caseId),
            ("caseVersion", ids.NewId()),
            ("configuration", ids.NewId()),
            ("release", version),
            ("stack", stackName),
            ("kind", statusKind),
            ("pass", statusKind == "PASSED"),
            ("at", executedAt.ToUniversalTime()));
    }

    /// <summary>
    /// A verdict on the issue in the release, recorded tomorrow so that no status the test sets is newer than it. A later call
    /// writes the current verdict.
    /// </summary>
    public Task VerdictRowAsync(
        Guid companyId, Guid releaseId, string key, string result, Guid userId, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            """
            INSERT INTO release_check (id, company_id, release_id, issue_id, result, checked, note, created_at, created_by)
            VALUES (@id, @company, @release, (SELECT id FROM issue WHERE issue_key = @key), @result,
                    CASE WHEN @result IN ('PASS', 'FAIL') THEN 'SCREEN' END,
                    CASE WHEN @result IN ('FAIL', 'NOT_TESTED') THEN 'seeded' END,
                    now() + interval '1 day', @user)
            """,
            cancellationToken,
            ("id", ids.NewId()),
            ("company", companyId),
            ("release", releaseId),
            ("key", key),
            ("result", result),
            ("user", userId));

    public Task MustTestIssueRowAsync(Guid companyId, string key, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE issue SET must_test = true WHERE issue_key = @key",
            cancellationToken,
            ("key", key));
}

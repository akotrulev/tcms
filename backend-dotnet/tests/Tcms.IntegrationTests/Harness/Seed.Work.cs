namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The rows the work-board tests write past the API (plan 030 Q3), as the Java <c>work</c> tests did by SQL: the board is a
/// projection over other modules' tables, so its fixtures put those rows where a test needs them.
/// </summary>
public sealed partial class Seed
{
    /// <summary>An active member whose membership name is <paramref name="displayName"/>, not the account's canonical name.</summary>
    public async Task<Guid> WorkMemberAsync(
        Guid companyId, string canonicalName, string displayName, CancellationToken cancellationToken)
    {
        var userId = await AccountAsync($"{ids.NewId():N}@work.example.test", canonicalName, null, cancellationToken);
        await MembershipAsync(companyId, userId, displayName, MembershipState.Active, cancellationToken);
        return userId;
    }

    /// <summary>A case titled <c>Case &lt;key&gt;</c> with its version 1, owned by <paramref name="ownerId"/>.</summary>
    public async Task<Guid> WorkCaseAsync(
        Guid companyId, Guid projectId, Guid suiteId, string key, long keySeq, Guid? ownerId, CancellationToken cancellationToken)
    {
        var id = await CaseAsync(
            companyId, projectId, new CaseRow(key, keySeq, $"Case {key}") { SuiteId = suiteId, OwnerId = ownerId }, cancellationToken);
        await CaseVersionAsync(companyId, id, new VersionRow(1, null, null, false, DateTimeOffset.UnixEpoch), cancellationToken);
        return id;
    }

    /// <summary>A manual run in <paramref name="status"/>.</summary>
    public async Task<Guid> WorkRunAsync(
        Guid companyId, Guid projectId, string key, long keySeq, string status, CancellationToken cancellationToken)
    {
        var id = await RunAsync(companyId, projectId, new RunRow(key, keySeq), cancellationToken);
        await InCompanyAsync(
            companyId,
            "UPDATE test_run SET status = @status WHERE id = @run",
            cancellationToken,
            ("status", status),
            ("run", id));
        return id;
    }

    /// <summary>An unrecorded execution of <paramref name="caseId"/> assigned to <paramref name="assigneeId"/>.</summary>
    public async Task<Guid> AssignedExecutionAsync(
        Guid companyId, Guid projectId, Guid runId, Guid caseId, Guid assigneeId, CancellationToken cancellationToken)
    {
        var id = await ExecutionAsync(companyId, projectId, runId, caseId, cancellationToken);
        await InCompanyAsync(
            companyId,
            "UPDATE test_execution SET assignee_id = @assignee WHERE id = @execution",
            cancellationToken,
            ("assignee", assigneeId),
            ("execution", id));
        return id;
    }

    /// <summary>A verdict on the execution, in the first of its project's case statuses, executed now.</summary>
    public Task RecordExecutionRowAsync(Guid companyId, Guid projectId, Guid executionId, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            """
            UPDATE test_execution SET status_id = (SELECT id FROM case_status WHERE project_id = @project LIMIT 1), executed_at = now()
             WHERE id = @execution
            """,
            cancellationToken,
            ("project", projectId),
            ("execution", executionId));

    /// <summary>A <c>case_health</c> row raising <c>never_executed</c>.</summary>
    public Task NeverExecutedSignalAsync(Guid companyId, Guid projectId, Guid caseId, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "INSERT INTO case_health (case_id, company_id, project_id, never_executed, computed_at) VALUES (@case, @company, @project, true, now())",
            cancellationToken,
            ("case", caseId),
            ("company", companyId),
            ("project", projectId));

    /// <summary>A review of version 1 of a subject, in <paramref name="state"/>.</summary>
    public async Task<Guid> ReviewRowAsync(
        Guid companyId,
        Guid projectId,
        string subjectType,
        Guid subjectId,
        string state,
        Guid createdBy,
        CancellationToken cancellationToken)
    {
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO review (id, company_id, project_id, subject_type, subject_id, subject_version_no, state, created_by, created_at)
            VALUES (@id, @company, @project, @type, @subject, 1, @state, @by, now())
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("project", projectId),
            ("type", subjectType),
            ("subject", subjectId),
            ("state", state),
            ("by", createdBy));
        return id;
    }

    /// <summary>A request of one person; a null asker is an offboarded one.</summary>
    public Task AskReviewerAsync(Guid companyId, Guid reviewId, Guid userId, Guid? askedBy, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            """
            INSERT INTO review_assignment (id, company_id, review_id, assignee_user_id, assigned_by)
            VALUES (@id, @company, @review, @user, CAST(@by AS uuid))
            """,
            cancellationToken,
            ("id", ids.NewId()),
            ("company", companyId),
            ("review", reviewId),
            ("user", userId),
            ("by", (object?)askedBy ?? DBNull.Value));

    public Task AskTeamAsync(Guid companyId, Guid reviewId, Guid teamId, Guid askedBy, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            """
            INSERT INTO review_assignment (id, company_id, review_id, assignee_team_id, assigned_by)
            VALUES (@id, @company, @review, @team, @by)
            """,
            cancellationToken,
            ("id", ids.NewId()),
            ("company", companyId),
            ("review", reviewId),
            ("team", teamId),
            ("by", askedBy));

    /// <summary>One person's note on a card, unflagged, written past the endpoint.</summary>
    public Task CardAnnotationRowAsync(
        Guid companyId, Guid userId, string sourceType, Guid sourceId, string note, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            """
            INSERT INTO derived_item_annotation (company_id, user_id, source_type, source_id, note, flagged)
            VALUES (@company, @user, @type, @source, @note, false)
            """,
            cancellationToken,
            ("company", companyId),
            ("user", userId),
            ("type", sourceType),
            ("source", sourceId),
            ("note", note));
}

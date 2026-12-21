namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The rows plan 037's acceptance tests arrange past the API (Q1): an issue put into a status with the instant it entered it, a Blocked
/// mark, a label, a type flag. The mover, the block operation and the board listing are the subjects, so none of them arranges its own
/// input.
/// </summary>
public sealed partial class Seed
{
    /// <summary>
    /// The issue's status written onto its row, entered at <paramref name="enteredAt"/>; <c>done_at</c> follows a <c>DONE</c>-kind status as the
    /// mover leaves it, and is cleared otherwise.
    /// </summary>
    public Task IssueInStatusRowAsync(Guid companyId, string key, Guid statusId, DateTimeOffset enteredAt, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            """
            UPDATE issue SET status_id = @status,
                             status_entered_at = @entered,
                             done_at = CASE WHEN (SELECT kind FROM issue_status WHERE id = @status) = 'DONE' THEN @entered ELSE NULL END
             WHERE issue_key = @key
            """,
            cancellationToken,
            ("key", key),
            ("status", statusId),
            ("entered", enteredAt.ToUniversalTime()));

    /// <summary>The issue's <c>done_at</c> written alone, for the first time it was done before it was done again.</summary>
    public Task IssueDoneAtRowAsync(Guid companyId, string key, DateTimeOffset doneAt, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE issue SET done_at = @done WHERE issue_key = @key",
            cancellationToken,
            ("key", key),
            ("done", doneAt.ToUniversalTime()));

    /// <summary>The Blocked mark written onto the issue's row: both columns together, as the check requires.</summary>
    public Task IssueBlockRowAsync(
        Guid companyId, string key, string reason, Guid? by, DateTimeOffset at, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE issue SET blocked_at = @at, blocked_reason = @reason, blocked_by = CAST(@by AS uuid) WHERE issue_key = @key",
            cancellationToken,
            ("key", key),
            ("reason", reason),
            ("by", (object?)by ?? DBNull.Value),
            ("at", at.ToUniversalTime()));

    /// <summary>The Blocked mark moved a day back, so a block written next cannot stamp the same instant on the frozen clock.</summary>
    public Task BackdateIssueBlockRowAsync(Guid companyId, string key, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE issue SET blocked_at = blocked_at - interval '1 day' WHERE issue_key = @key",
            cancellationToken,
            ("key", key));

    /// <summary>Every <c>tracker.issues_changed</c> row of the company marked sent, so a pending one afterwards is a write the test made.</summary>
    public Task OutboxIssuesChangedSentRowsAsync(Guid companyId, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE outbox SET status = 'SENT' WHERE event_type = 'tracker.issues_changed'",
            cancellationToken);

    /// <summary>The project's issue type <paramref name="typeName"/> flagged, or not, as starting on the refinement board.</summary>
    public Task IssueTypeNeedsRefinementRowAsync(
        Guid companyId, Guid projectId, string typeName, bool needsRefinement, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE issue_type SET needs_refinement = @flag WHERE project_id = @project AND name = @type",
            cancellationToken,
            ("project", projectId),
            ("type", typeName),
            ("flag", needsRefinement));

    /// <summary>A label of the project and its assignment to the issue.</summary>
    public async Task IssueLabelRowAsync(
        Guid companyId, Guid projectId, string key, string labelName, CancellationToken cancellationToken)
    {
        var label = ids.NewId();
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO issue_label (id, company_id, project_id, name, color)
            VALUES (@label, @company, @project, @name, '#336699')
            """,
            cancellationToken,
            ("label", label),
            ("company", companyId),
            ("project", projectId),
            ("name", labelName));
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO issue_label_assignment (company_id, issue_id, label_id)
            SELECT @company, id, @label FROM issue WHERE issue_key = @key
            """,
            cancellationToken,
            ("company", companyId),
            ("label", label),
            ("key", key));
    }
}

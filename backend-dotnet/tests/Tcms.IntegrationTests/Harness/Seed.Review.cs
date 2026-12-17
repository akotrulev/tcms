using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The rows the review tests stand on (plan 026 Q6): review subjects keyed as the Java fixture keyed them, the review
/// opt-in, review rows written past the API for the impact counts, a draft documentation page, and the team row deleted
/// past the team endpoint. The Java tests wrote these through SQL or their entities; this writes the same rows.
/// </summary>
public sealed partial class Seed
{
    /// <summary>A root suite keyed <paramref name="key"/> and called <paramref name="name"/>, DRAFT at version 1.</summary>
    public async Task<Guid> KeyedSuiteAsync(
        Guid companyId, Guid projectId, string key, long keySeq, string name, CancellationToken cancellationToken)
    {
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO suite (id, company_id, project_id, key, key_seq, name, position, lifecycle_status, current_version_no)
            VALUES (@id, @company, @project, @key, @seq, @name, 0, 'DRAFT', 1)
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("project", projectId),
            ("key", key),
            ("seq", keySeq),
            ("name", name));
        return id;
    }

    /// <summary>
    /// A case keyed <paramref name="key"/> in <paramref name="suiteId"/>, DRAFT, structured, manual, critical and high —
    /// where every case on a real instance starts.
    /// </summary>
    public async Task<Guid> KeyedCaseAsync(
        Guid companyId, Guid projectId, Guid suiteId, string key, long keySeq, string title, CancellationToken cancellationToken)
    {
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO test_case (id, company_id, project_id, suite_id, key, key_seq, title, step_format, priority, severity,
                                   lifecycle_status, automation_status, current_version_no, lock_version)
            VALUES (@id, @company, @project, @suite, @key, @seq, @title, 'STRUCTURED', 'CRITICAL', 'HIGH',
                    'DRAFT', 'MANUAL', 1, 1)
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("project", projectId),
            ("suite", suiteId),
            ("key", key),
            ("seq", keySeq),
            ("title", title));
        return id;
    }

    /// <summary>
    /// §6g's review turned on for every subject type of <paramref name="projectId"/>, with a peer minimum of
    /// <paramref name="requiredPeerReviews"/> and the author-cannot-approve rule off when
    /// <paramref name="authorMayApproveOwnWork"/>; <c>RETAIN</c>, nothing gated on approval, nobody named as the editor.
    /// </summary>
    public Task ReviewSettingsAsync(
        Guid companyId, Guid projectId, int requiredPeerReviews, bool authorMayApproveOwnWork, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            """
            INSERT INTO project_settings (project_id, company_id, review_enabled_case, review_enabled_suite, review_enabled_plan,
                                          review_enabled_doc, required_peer_reviews, author_may_approve_own_work,
                                          edit_after_approval, require_approved_case_for_run)
            VALUES (@project, @company, true, true, true, true, @peers, @authorMay, 'RETAIN', false)
            ON CONFLICT (project_id) DO UPDATE
               SET review_enabled_case = true, review_enabled_suite = true, review_enabled_plan = true,
                   review_enabled_doc = true, required_peer_reviews = EXCLUDED.required_peer_reviews,
                   author_may_approve_own_work = EXCLUDED.author_may_approve_own_work, edit_after_approval = 'RETAIN',
                   require_approved_case_for_run = false, updated_at = now()
            """,
            cancellationToken,
            ("project", projectId),
            ("company", companyId),
            ("peers", requiredPeerReviews),
            ("authorMay", authorMayApproveOwnWork));

    /// <summary>
    /// An IN_REVIEW review of a <paramref name="subjectType"/> nobody seeded, submitted by <paramref name="submitterId"/>
    /// at version 1 with a peer minimum of 1. The subject id has no foreign key — the property that lets a review outlive
    /// its subject — so the row stands alone.
    /// </summary>
    public async Task<Guid> OpenReviewAsync(
        Guid companyId, Guid projectId, ReviewSubjectType subjectType, Guid submitterId, CancellationToken cancellationToken)
    {
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO review (id, company_id, project_id, subject_type, subject_id, subject_version_no, state,
                                required_peer_reviews, created_by)
            VALUES (@id, @company, @project, @type, @subject, 1, 'IN_REVIEW', 1, @submitter)
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("project", projectId),
            ("type", subjectType.ToString()),
            ("subject", ids.NewId()),
            ("submitter", submitterId));
        return id;
    }

    /// <summary>Closes <paramref name="reviewId"/> as its submitter withdrawing it.</summary>
    public Task WithdrawReviewAsync(Guid companyId, Guid reviewId, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId, "UPDATE review SET state = 'WITHDRAWN' WHERE id = @id", cancellationToken, ("id", reviewId));

    /// <summary>A PEER_REVIEW participation of <paramref name="userId"/> on <paramref name="reviewId"/>, with no comment.</summary>
    public Task PeerVerdictAsync(
        Guid companyId, Guid reviewId, Guid userId, ReviewVerdict verdict, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            """
            INSERT INTO review_participation (id, company_id, review_id, user_id, kind, verdict)
            VALUES (@id, @company, @review, @user, 'PEER_REVIEW', @verdict)
            """,
            cancellationToken,
            ("id", ids.NewId()),
            ("company", companyId),
            ("review", reviewId),
            ("user", userId),
            ("verdict", verdict.ToString()));

    /// <summary>
    /// A live DRAFT page keyed <paramref name="key"/> at the root of <paramref name="projectId"/>'s documentation space
    /// (the project defaults create the space).
    /// </summary>
    public Task DraftDocPageAsync(Guid companyId, Guid projectId, string key, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            """
            INSERT INTO doc_page (id, company_id, space_id, project_id, key, key_seq, path, slug, title, status)
            SELECT @id, @company, space.id, @project, @key, 1, CAST(@path AS ltree), 'draft', 'Draft page', 'DRAFT'
              FROM doc_space space
             WHERE space.project_id = @project
            """,
            cancellationToken,
            ("id", ids.NewId()),
            ("company", companyId),
            ("project", projectId),
            ("key", key),
            ("path", $"p{ids.NewId():N}"));

    /// <summary>
    /// Deletes <paramref name="teamId"/>'s row directly: the team endpoint refuses a team holding grants, and what the
    /// review tests assert is the database's cascade onto a team that is legitimately deleted.
    /// </summary>
    public Task DeleteTeamRowAsync(Guid companyId, Guid teamId, CancellationToken cancellationToken) =>
        InCompanyAsync(companyId, "DELETE FROM team WHERE id = @id", cancellationToken, ("id", teamId));
}

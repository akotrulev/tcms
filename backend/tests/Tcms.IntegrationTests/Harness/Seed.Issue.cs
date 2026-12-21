namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The fixture the tracker's tests stand on (plan 030 Q1), the port of the Java <c>TrackerEndpointTestBase</c>: a company, active
/// members, project grants, and projects seeded through <c>tcms_seed_project_defaults</c> — which is what gives a project its eleven
/// statuses, six issue types, the moves between them and its three boards. Seeding those by hand would be a second definition of a
/// project's workflow. Q2 and Q3 reuse it.
/// </summary>
/// <remarks>
/// Where the Java used fixed ids, slugs and a per-test clear of the issue tables, each test here seeds a company of its own.
/// </remarks>
public sealed partial class Seed
{
    /// <summary>A company with the display-key counters <c>provision-company</c> writes (a doc page takes <c>DOC-n</c> from one).</summary>
    public async Task<Guid> TrackerCompanyAsync(CancellationToken cancellationToken)
    {
        var companyId = await CompanyAsync(cancellationToken);
        await CompanyDefaultsAsync(companyId, cancellationToken);
        return companyId;
    }

    /// <summary>A project keyed <paramref name="key"/> and named <paramref name="name"/>, with its defaults.</summary>
    public async Task<Guid> TrackerProjectAsync(Guid companyId, string key, string name, CancellationToken cancellationToken)
    {
        var projectId = await NamedProjectAsync(companyId, key, name, cancellationToken);
        await ProjectDefaultsAsync(companyId, projectId, cancellationToken);
        return projectId;
    }

    /// <summary>An active member of <paramref name="companyId"/> under <paramref name="displayName"/>, granted nothing.</summary>
    public async Task<Guid> TrackerMemberAsync(Guid companyId, string displayName, CancellationToken cancellationToken)
    {
        var userId = await AccountAsync($"{ids.NewId():N}@tracker.example.test", displayName, null, cancellationToken);
        await MembershipAsync(companyId, userId, displayName, MembershipState.Active, cancellationToken);
        return userId;
    }

    /// <summary>A member holding <paramref name="roleId"/> on each of <paramref name="projectIds"/>.</summary>
    public async Task<Guid> TrackerMemberAsync(
        Guid companyId, string displayName, Guid roleId, IReadOnlyList<Guid> projectIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(projectIds);
        var userId = await TrackerMemberAsync(companyId, displayName, cancellationToken);
        foreach (var projectId in projectIds)
        {
            await ProjectGrantAsync(companyId, roleId, userId, projectId, cancellationToken);
        }

        return userId;
    }

    /// <summary>
    /// A story written by SQL into the project's first status, keyed <paramref name="key"/> — for an issue a test only needs to exist
    /// where no caller of its own could file it (another company's).
    /// </summary>
    public Task StoryRowAsync(Guid companyId, Guid projectId, string key, string title, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            """
            INSERT INTO issue (id, company_id, project_id, key_seq, issue_key, type_id, status_id, title)
            SELECT @id, @company, @project, 1, @key, t.id, s.id, @title
              FROM issue_type t, issue_status s
             WHERE t.project_id = @project AND t.name = 'Story' AND s.project_id = @project AND s.position = 0
            """,
            cancellationToken,
            ("id", ids.NewId()),
            ("company", companyId),
            ("project", projectId),
            ("key", key),
            ("title", title));

    /// <summary>
    /// A move written straight into <c>issue_transition</c>, between two statuses named as the project names them — for the one test
    /// that wants a pair the seed does not list to exist, so the refusal it asserts is the service's own.
    /// </summary>
    public Task AllowIssueMoveAsync(Guid companyId, Guid projectId, string from, string to, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            """
            INSERT INTO issue_transition (company_id, project_id, from_status_id, to_status_id)
            SELECT f.company_id, f.project_id, f.id, t.id
              FROM issue_status f, issue_status t
             WHERE f.project_id = @project AND f.name = @from AND t.project_id = @project AND t.name = @to
            """,
            cancellationToken,
            ("project", projectId),
            ("from", from),
            ("to", to));

    /// <summary>Takes one move out of the project's workflow, so the allow-list refuses it: the seed allows every move between two statuses.</summary>
    public Task RemoveIssueMoveAsync(Guid companyId, Guid projectId, string from, string to, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            """
            DELETE FROM issue_transition
             WHERE project_id = @project
               AND from_status_id = (SELECT id FROM issue_status WHERE project_id = @project AND name = @from)
               AND to_status_id = (SELECT id FROM issue_status WHERE project_id = @project AND name = @to)
            """,
            cancellationToken,
            ("project", projectId),
            ("from", from),
            ("to", to));

    /// <summary>A status written onto the issue's row, for a step that needs no move: the issue starts a test already in it.</summary>
    public Task PutIssueInStatusAsync(
        Guid companyId, Guid projectId, string key, string statusName, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            """
            UPDATE issue SET status_id = (SELECT id FROM issue_status WHERE project_id = @project AND name = @status)
             WHERE issue_key = @key
            """,
            cancellationToken,
            ("project", projectId),
            ("status", statusName),
            ("key", key));

    /// <summary>
    /// Moves the issue's <c>status_entered_at</c> and <c>done_at</c> one day back (a null <c>done_at</c> stays null), so an instant the
    /// backend writes next cannot equal the stored one: the shared .NET host's clock is frozen, and two writes would otherwise stamp the
    /// same instant.
    /// </summary>
    public Task BackdateIssueInstantsAsync(Guid companyId, string key, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            """
            UPDATE issue SET status_entered_at = status_entered_at - interval '1 day', done_at = done_at - interval '1 day'
             WHERE issue_key = @key
            """,
            cancellationToken,
            ("key", key));

    /// <summary>Renames the project's status <paramref name="from"/>, so nothing can find it by its seeded name.</summary>
    public Task RenameIssueStatusAsync(
        Guid companyId, Guid projectId, string from, string to, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE issue_status SET name = @to WHERE project_id = @project AND name = @from",
            cancellationToken,
            ("project", projectId),
            ("from", from),
            ("to", to));

    /// <summary>Removes the company's <c>doc_link</c> rows — the withdrawal the mirror has to follow, written past the endpoint.</summary>
    public Task DeleteDocLinksAsync(Guid companyId, CancellationToken cancellationToken) =>
        InCompanyAsync(companyId, "DELETE FROM doc_link", cancellationToken);

    /// <summary>
    /// A page version a minute newer than both the database's clock and the page's latest version — what <c>stale</c> compares. Written directly because editing the page
    /// through its endpoint can also move the issue's own <c>updated_at</c>, and the comparison is the point.
    /// </summary>
    public Task TouchDocPageVersionAsync(Guid companyId, Guid pageId, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            """
            INSERT INTO doc_page_version (id, company_id, page_id, version_no, snapshot, content_hash, created_at)
            VALUES (gen_random_uuid(), @company, @page,
                    (SELECT COALESCE(max(version_no), 0) + 1 FROM doc_page_version WHERE page_id = @page),
                    '{}'::jsonb, 'test-touch',
                    GREATEST(now(), (SELECT max(created_at) FROM doc_page_version WHERE page_id = @page)) + interval '1 minute')
            """,
            cancellationToken,
            ("company", companyId),
            ("page", pageId));
}

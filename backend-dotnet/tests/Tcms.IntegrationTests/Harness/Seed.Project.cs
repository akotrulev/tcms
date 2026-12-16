namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The rows the project tests stand on (plan 026 Q5): described and archived projects, live and soft-deleted cases for
/// <c>caseCount</c>, a Feature tree and a project-added status. The Java fixtures saved some of these through entities
/// and wrote the rest as SQL; this writes the rows either leaves, so the fixture stands on either backend.
/// </summary>
public sealed partial class Seed
{
    /// <summary>
    /// A project in <paramref name="companyId"/> keyed <paramref name="key"/>, called <paramref name="name"/>, in the first
    /// of the eight colours; archived now when <paramref name="archived"/>.
    /// </summary>
    public async Task<Guid> DescribedProjectAsync(
        Guid companyId, string key, string name, string? description, bool archived, CancellationToken cancellationToken)
    {
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO project (id, company_id, key, name, description, color, archived_at)
            VALUES (@id, @company, @key, @name, CAST(@description AS text), 'project-1',
                    CASE WHEN @archived THEN now() END)
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("key", key),
            ("name", name),
            ("description", (object?)description ?? DBNull.Value),
            ("archived", archived));
        return id;
    }

    /// <summary>
    /// A project keyed <paramref name="key"/> and called "<c>&lt;key&gt; product</c>", with what every creation path seeds
    /// for it: statuses, the Default configuration, the Feature dimension and its issue-key counter.
    /// </summary>
    public async Task<Guid> ProjectWithDefaultsAsync(Guid companyId, string key, CancellationToken cancellationToken)
    {
        var project = await NamedProjectAsync(companyId, key, $"{key} product", cancellationToken);
        await ProjectDefaultsAsync(companyId, project, cancellationToken);
        return project;
    }

    /// <summary>
    /// A root suite and <paramref name="live"/> live cases then <paramref name="deleted"/> soft-deleted ones in
    /// <paramref name="projectId"/>, keyed <c>&lt;prefix&gt;-TS-1</c> and <c>&lt;prefix&gt;-TC-n</c> — display keys are unique per
    /// company, so two projects of one company take two prefixes.
    /// </summary>
    public Task CasesAsync(
        Guid companyId, Guid projectId, string prefix, int live, int deleted, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            """
            WITH root AS (
                INSERT INTO suite (id, company_id, project_id, key, key_seq, name)
                VALUES (@suite, @company, @project, @prefix || '-TS-1', 1, 'Root')
                RETURNING id
            )
            INSERT INTO test_case (id, company_id, project_id, suite_id, key, key_seq, title, deleted_at)
            SELECT gen_random_uuid(), @company, @project, root.id, @prefix || '-TC-' || n, n, 'Seeded case ' || n,
                   CASE WHEN n > @live THEN now() END
              FROM root, generate_series(1, @live + @deleted) AS n
            """,
            cancellationToken,
            ("suite", ids.NewId()),
            ("company", companyId),
            ("project", projectId),
            ("prefix", prefix),
            ("live", live),
            ("deleted", deleted));

    /// <summary>
    /// A value of <paramref name="projectId"/>'s Feature dimension (the project defaults must have run) at
    /// <paramref name="path"/> (an <c>ltree</c>), retired on 2026-01-01 when <paramref name="retired"/>.
    /// </summary>
    public async Task<Guid> FeatureValueAsync(
        Guid companyId,
        Guid projectId,
        Guid? parentId,
        string name,
        string path,
        string? color,
        int position,
        bool retired,
        CancellationToken cancellationToken)
    {
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO classification_value (id, company_id, dimension_id, parent_id, path, name, color, position, deleted_at)
            SELECT @id, @company, d.id, CAST(@parent AS uuid), CAST(@path AS ltree), @name, CAST(@color AS text), @position,
                   CASE WHEN @retired THEN TIMESTAMPTZ '2026-01-01T00:00:00Z' END
              FROM classification_dimension d
             WHERE d.project_id = @project AND d.key = 'feature'
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("parent", (object?)parentId ?? DBNull.Value),
            ("path", path),
            ("name", name),
            ("color", (object?)color ?? DBNull.Value),
            ("position", position),
            ("retired", retired),
            ("project", projectId));
        return id;
    }

    /// <summary>A status <paramref name="projectId"/> added beside its seeded seven.</summary>
    public async Task<Guid> CaseStatusAsync(
        Guid companyId, Guid projectId, CaseStatusRow status, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(status);
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO case_status (id, company_id, project_id, name, kind, color, is_final, counts_as_pass, position)
            VALUES (@id, @company, @project, @name, @kind, @color, @final, @pass, @position)
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("project", projectId),
            ("name", status.Name),
            ("kind", status.Kind),
            ("color", status.Color),
            ("final", status.IsFinal),
            ("pass", status.CountsAsPass),
            ("position", status.Position));
        return id;
    }

    /// <summary>Deletes <paramref name="projectId"/>'s issue-key counter row.</summary>
    /// <returns>The rows deleted.</returns>
    public Task<long> DeleteProjectKeyCounterAsync(Guid companyId, Guid projectId, CancellationToken cancellationToken) =>
        InCompanyScalarAsync<long>(
            companyId,
            "WITH gone AS (DELETE FROM project_key_sequence WHERE project_id = @project RETURNING 1) SELECT count(*) FROM gone",
            cancellationToken,
            ("project", projectId));
}

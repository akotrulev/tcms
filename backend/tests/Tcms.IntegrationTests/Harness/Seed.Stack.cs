namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The stack and release rows no operation can write (plan 036 Q1): a stack with a chosen name, position and archive instant, and a
/// <c>CUT</c> or <c>CLOSED</c> release, whose transitions are F8's and F10's. Also the placing of an existing issue in a stack and a
/// release, for the tests whose subject is something other than the operation that does it.
/// </summary>
public sealed partial class Seed
{
    /// <summary>A stack called <paramref name="name"/> at <paramref name="position"/>, with no release; archived at <paramref name="archivedAt"/> when given.</summary>
    public async Task<Guid> StackRowAsync(
        Guid companyId, Guid projectId, string name, int position, DateTimeOffset? archivedAt, CancellationToken cancellationToken)
    {
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO stack (id, company_id, project_id, name, "position", archived_at)
            VALUES (@id, @company, @project, @name, @position, CAST(@archived AS timestamptz))
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("project", projectId),
            ("name", name),
            ("position", position),
            ("archived", (object?)archivedAt?.ToUniversalTime() ?? DBNull.Value));
        return id;
    }

    /// <summary>An <c>OPEN</c> release of <paramref name="version"/> in <paramref name="stackId"/>, targeted at <paramref name="targetDate"/> when given.</summary>
    public Task<Guid> OpenReleaseRowAsync(
        Guid companyId, Guid projectId, Guid stackId, string version, DateOnly? targetDate, CancellationToken cancellationToken) =>
        ReleaseRowAsync(companyId, projectId, stackId, version, "OPEN", null, null, targetDate, cancellationToken);

    /// <summary>A <c>CUT</c> release, frozen at <paramref name="cutAt"/>.</summary>
    public Task<Guid> CutReleaseRowAsync(
        Guid companyId, Guid projectId, Guid stackId, string version, DateTimeOffset cutAt, CancellationToken cancellationToken) =>
        ReleaseRowAsync(companyId, projectId, stackId, version, "CUT", cutAt, null, null, cancellationToken);

    /// <summary>A <c>CLOSED</c> release: cut at <paramref name="cutAt"/>, closed at <paramref name="closedAt"/>.</summary>
    public Task<Guid> ClosedReleaseRowAsync(
        Guid companyId,
        Guid projectId,
        Guid stackId,
        string version,
        DateTimeOffset cutAt,
        DateTimeOffset closedAt,
        CancellationToken cancellationToken) =>
        ReleaseRowAsync(companyId, projectId, stackId, version, "CLOSED", cutAt, closedAt, null, cancellationToken);

    /// <summary>Writes the stack and the release of an existing issue as a person's PATCH and the include call would leave them.</summary>
    public Task PlaceIssueRowAsync(
        Guid companyId, string key, Guid? stackId, Guid? releaseId, DateTimeOffset? includedAt, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            """
            UPDATE issue SET stack_id = CAST(@stack AS uuid), release_id = CAST(@release AS uuid),
                             release_included_at = CAST(@included AS timestamptz)
             WHERE issue_key = @key
            """,
            cancellationToken,
            ("key", key),
            ("stack", (object?)stackId ?? DBNull.Value),
            ("release", (object?)releaseId ?? DBNull.Value),
            ("included", (object?)includedAt?.ToUniversalTime() ?? DBNull.Value));

    /// <summary>The issue's <c>deleted_at</c> set, as deleting it leaves the row.</summary>
    public Task SoftDeleteIssueRowAsync(Guid companyId, string key, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE issue SET deleted_at = now() WHERE issue_key = @key",
            cancellationToken,
            ("key", key));

    /// <summary>A code repository of the project, written past the API, optionally naming a stack.</summary>
    public async Task<Guid> RepositoryRowAsync(
        Guid companyId, Guid projectId, string name, Guid? stackId, CancellationToken cancellationToken)
    {
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO project_repository (id, company_id, project_id, name, url, default_branch, subdirectory, build_command, position, stack_id)
            VALUES (@id, @company, @project, @name, @url, 'main', '/', 'make', 0, CAST(@stack AS uuid))
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("project", projectId),
            ("name", name),
            ("url", $"https://git.example.test/{name}.git"),
            ("stack", (object?)stackId ?? DBNull.Value));
        return id;
    }

    private async Task<Guid> ReleaseRowAsync(
        Guid companyId,
        Guid projectId,
        Guid stackId,
        string version,
        string status,
        DateTimeOffset? cutAt,
        DateTimeOffset? closedAt,
        DateOnly? targetDate,
        CancellationToken cancellationToken)
    {
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO release (id, company_id, project_id, stack_id, version, sort_key, status, target_date, cut_at, closed_at)
            VALUES (@id, @company, @project, @stack, @version, @sortKey, @status, CAST(@target AS date),
                    CAST(@cut AS timestamptz), CAST(@closed AS timestamptz))
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("project", projectId),
            ("stack", stackId),
            ("version", version),
            ("sortKey", Tcms.Http.ReleaseSortKey.Of(version) ?? version),
            ("status", status),
            ("target", (object?)targetDate ?? DBNull.Value),
            ("cut", (object?)cutAt?.ToUniversalTime() ?? DBNull.Value),
            ("closed", (object?)closedAt?.ToUniversalTime() ?? DBNull.Value));
        return id;
    }
}

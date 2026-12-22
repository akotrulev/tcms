using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Testing;

/// <summary>One company's rows as <c>tcms_owner</c>: what a step may write, to show that a refused one wrote none of it.</summary>
public sealed class StepProbe(string ownerConnectionString, Guid companyId)
{
    /// <summary>
    /// Every release with its marks, every issue with its release, status and part, every release area, and how many checks, files
    /// and audit rows there are. Two equal readings mean nothing moved and nothing was recorded between them.
    /// </summary>
    public async Task<IReadOnlyList<string>> SnapshotAsync(CancellationToken cancellationToken) =>
        await LinesAsync(
            """
            SELECT line FROM (
                SELECT 1 AS section, 'release ' || s.name || ' ' || r.version || ' ' || r.status
                       || ' production=' || coalesce(r.production_at::text, '-') || ' by=' || coalesce(r.production_by::text, '-')
                       || ' closed=' || coalesce(r.closed_at::text, '-') || ' by=' || coalesce(r.closed_by::text, '-') AS line
                  FROM release r JOIN stack s ON s.id = r.stack_id
                UNION ALL
                SELECT 2, 'issue ' || i.issue_key || ' release=' || coalesce(i.release_id::text, '-')
                       || ' included=' || (i.release_included_at IS NOT NULL)::text || ' status=' || t.name
                       || ' part=' || coalesce(i.release_part::text, '-') || ' deleted=' || (i.deleted_at IS NOT NULL)::text
                  FROM issue i JOIN issue_status t ON t.id = i.status_id
                UNION ALL
                SELECT 3, 'area ' || release_id::text || ' ' || coalesce(area_id::text, '-') || ' ' || part::text
                       || ' owner=' || coalesce(owner_id::text, '-') || ' started=' || coalesce(testing_started_at::text, '-')
                  FROM release_area
                UNION ALL
                SELECT 4, 'checks ' || count(*)::text FROM release_check
                UNION ALL
                SELECT 5, 'files ' || count(*)::text FROM attachment
                UNION ALL
                SELECT 6, 'audit ' || count(*)::text FROM audit_event
            ) AS everything
            ORDER BY section, line
            """,
            cancellationToken);

    /// <summary>The <c>release_part</c> and <c>release_part_area_id</c> of each issue, in the order asked; <c>-</c> for null.</summary>
    public async Task<IReadOnlyList<string>> PartsAsync(IReadOnlyList<string> keys, CancellationToken cancellationToken)
    {
        var parts = new List<string>();
        foreach (var key in keys)
        {
            parts.AddRange(await LinesAsync(
                """
                SELECT coalesce(release_part::text, '-') || ' ' || coalesce(release_part_area_id::text, '-')
                  FROM issue WHERE issue_key = @key
                """,
                cancellationToken,
                ("key", key)));
        }

        return parts;
    }

    private async Task<IReadOnlyList<string>> LinesAsync(
        string sql, CancellationToken cancellationToken, params (string Name, object? Value)[] parameters)
    {
        await using var transaction = await CompanyTransaction.BeginAsync(ownerConnectionString, companyId, cancellationToken);
        return await transaction.QueryAsync(sql, reader => reader.GetString(0), cancellationToken, parameters);
    }
}

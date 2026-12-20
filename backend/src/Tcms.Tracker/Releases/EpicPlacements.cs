using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy.Persistence;

namespace Tcms.Tracker.Releases;

/// <summary>An epic and a release one of its descendants targets or is in.</summary>
internal sealed record EpicPlacement(Guid EpicId, Guid ReleaseId);

/// <summary>
/// The epics a release shows (and the epic rows of a project): an epic carries no release of its own (plan 036), so it is listed under every release a descendant
/// of it, at any depth, targets or is in.
/// </summary>
internal static class EpicPlacements
{
    /// <summary>Each (epic, release) pair of a project, deleted issues left out. <c>UNION</c> ends a cycle in the parent chain.</summary>
    public static async Task<IReadOnlyList<EpicPlacement>> EpicPlacementsOfAsync(
        this TcmsDbContext db, Guid projectId, CancellationToken cancellationToken) =>
        await db.Database.SqlQuery<EpicPlacement>(
            $"""
            WITH RECURSIVE tree(epic_id, node_id) AS (
                SELECT i.id, i.id
                  FROM issue      i
                  JOIN issue_type t ON t.id = i.type_id
                 WHERE i.project_id = {projectId}
                   AND i.deleted_at IS NULL
                   AND t.level = 'EPIC'
                UNION
                SELECT tree.epic_id, c.id
                  FROM tree
                  JOIN issue c ON c.parent_id = tree.node_id AND c.deleted_at IS NULL)
            SELECT DISTINCT tree.epic_id AS "EpicId", n.release_id AS "ReleaseId"
              FROM tree
              JOIN issue n ON n.id = tree.node_id
             WHERE n.release_id IS NOT NULL
            """).ToListAsync(cancellationToken);

    /// <summary>Every epic of the project, by start date with the dateless last, then by key number.</summary>
    public static async Task<IReadOnlyList<EpicRow>> EpicsOfAsync(
        this TcmsDbContext db, Guid projectId, CancellationToken cancellationToken) =>
        // backend/src/main/java/com/tcms/tracker/release/RoadmapService.java:126
        await db.Database.SqlQuery<EpicRow>(
            $"""
            SELECT i.id AS "Id", i.issue_key AS "Key", i.title AS "Title", i.start_date AS "StartDate",
                   i.target_date AS "TargetDate", s.kind AS "Kind"
              FROM issue        i
              JOIN issue_type   t ON t.id = i.type_id
              JOIN issue_status s ON s.id = i.status_id
             WHERE i.project_id = {projectId}
               AND i.deleted_at IS NULL
               AND t.level = 'EPIC'
             ORDER BY i.start_date NULLS LAST, i.key_seq
            """).ToListAsync(cancellationToken);
}

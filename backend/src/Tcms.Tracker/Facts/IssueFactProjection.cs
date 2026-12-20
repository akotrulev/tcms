using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Tcms.Http.Telemetry;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Tracker.Facts;

/// <summary>
/// The only writer of <c>issue_fact</c> — the Java <c>IssueFactProjection</c>. The moment a downstream module writes it, the
/// tracker is no longer the authority on issue state and the two disagree silently.
/// </summary>
/// <remarks>
/// One whole-company upsert bounded by RLS, so a repeated delivery costs a repeated statement. A deleted issue is mirrored, not
/// removed: a report over a closed period must not change when somebody tidies the backlog. <c>release_assigned_at</c> is
/// stamped by this statement, and restamped only when the release changes. <c>stack_id</c> and <c>release_included_at</c> are copied
/// from the issue as they stand: the issue holds the moment, so the fact never invents one.
/// </remarks>
internal sealed class IssueFactProjection(TcmsDbContext db, ICompanyContext companyContext) : IIssueFactProjection
{
    // backend/src/main/java/com/tcms/tracker/IssueFactProjection.java:79
    private const string ProjectIssues = """
        INSERT INTO issue_fact (
                issue_id, company_id, project_id, issue_key, title,
                type_name, type_level, counts_toward_completion,
                status_name, status_kind, epic_id, parent_id, assignee_id, estimate_hours,
                release_id, created_at, status_entered_at, done_at, release_assigned_at,
                deleted_at, stack_id, release_included_at)
        SELECT i.id, i.company_id, i.project_id, i.issue_key, i.title,
               t.name, t.level, t.counts_toward_completion,
               -- 021 R10: the status the issue is IN, at every level. An epic used to get a
               -- CASE over its children here and a lateral join to spell the derived kind
               -- with one of this project's own status names; both are gone, because the
               -- epic's own row is now the answer the wire gives.
               s.name, s.kind,
               CASE WHEN pt.level = 'EPIC' THEN p.id
                    WHEN gt.level = 'EPIC' THEN g.id
               END,
               i.parent_id, i.assignee_id, i.estimate_hours, i.release_id,
               i.created_at, i.status_entered_at, i.done_at,
               CASE WHEN i.release_id IS NOT NULL THEN now() END,
               i.deleted_at, i.stack_id, i.release_included_at
          FROM issue            i
          JOIN issue_type       t  ON t.id  = i.type_id
          JOIN issue_status     s  ON s.id  = i.status_id
          LEFT JOIN issue       p  ON p.id  = i.parent_id
          LEFT JOIN issue_type  pt ON pt.id = p.type_id
          LEFT JOIN issue       g  ON g.id  = p.parent_id
          LEFT JOIN issue_type  gt ON gt.id = g.type_id
            ON CONFLICT (issue_id) DO UPDATE
           SET issue_key                = EXCLUDED.issue_key,
               title                    = EXCLUDED.title,
               type_name                = EXCLUDED.type_name,
               type_level               = EXCLUDED.type_level,
               counts_toward_completion = EXCLUDED.counts_toward_completion,
               status_name              = EXCLUDED.status_name,
               status_kind              = EXCLUDED.status_kind,
               epic_id                  = EXCLUDED.epic_id,
               parent_id                = EXCLUDED.parent_id,
               assignee_id              = EXCLUDED.assignee_id,
               estimate_hours           = EXCLUDED.estimate_hours,
               release_id               = EXCLUDED.release_id,
               -- FIRST pointed at its CURRENT release, which is what M9's burn-up scope line
               -- measures against release.created_at. Three arms and each is load-bearing:
               -- a re-projection must not restamp an assignment that has not changed (or the
               -- scope line grows every tick); clearing the release clears the moment (a null
               -- release with a timestamp would claim scope was added to nothing); and a MOVE
               -- from 2.4 to 2.5 restamps, because it IS scope added to 2.5.
               release_assigned_at      = CASE
                   WHEN EXCLUDED.release_id IS NULL                                 THEN NULL
                   WHEN issue_fact.release_id IS DISTINCT FROM EXCLUDED.release_id
                        THEN EXCLUDED.release_assigned_at
                   ELSE issue_fact.release_assigned_at
               END,
               status_entered_at        = EXCLUDED.status_entered_at,
               done_at                  = EXCLUDED.done_at,
               deleted_at               = EXCLUDED.deleted_at,
               stack_id                 = EXCLUDED.stack_id,
               release_included_at      = EXCLUDED.release_included_at
        """;

    public async Task<int> RefreshAsync(CancellationToken cancellationToken)
    {
        var companyId = companyContext.CompanyId ?? throw new CompanyContextMissingException();
        using var activity = TrackerTelemetry.Source.StartActivity(TrackerTelemetry.IssueFactRefreshSpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, companyId);
        try
        {
            var facts = await db.Database.ExecuteSqlRawAsync(ProjectIssues, cancellationToken);
            activity?.SetTag(TrackerTelemetry.RowsTag, facts);
            return facts;
        }
        catch (Exception failure)
        {
            activity.Failed(failure);
            throw;
        }
    }
}

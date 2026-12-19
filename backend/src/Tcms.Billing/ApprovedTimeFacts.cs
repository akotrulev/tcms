using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy.Persistence;

namespace Tcms.Billing;

/// <summary>
/// The one file in this module that names a table of <c>time</c> (plan 032 D7). Read-only. Every statement counts approved hours
/// against an issue alone, except <see cref="UnapprovedOnAsync"/>: the other four kinds of entry have no project, so no client, no
/// rate and no budget. No statement carries a company predicate — RLS is the company — and none decides who may see an hour.
/// </summary>
internal sealed class ApprovedTimeFacts(TcmsDbContext db)
{
    private const string ApprovedColumns = """
        SELECT e.id AS "TimeEntryId", e.person_id AS "PersonId", e.project_id AS "ProjectId", e.subject_id AS "SubjectId",
               e.spent_on AS "SpentOn", e.hours AS "Hours", p.decided_at AS "ApprovedAt", p.decided_by AS "ApprovedBy"
          FROM time_entry e
          JOIN timesheet_period p ON p.id = e.period_id
         WHERE e.subject_type = 'ISSUE'
           AND e.project_id = ANY({0})
           AND p.state = 'APPROVED'
        """;

    /// <summary>
    /// Every approved hour on these projects, all time, hours already invoiced included: a budget is what a project has consumed,
    /// whether or not anyone has been billed for it.
    /// </summary>
    public async Task<IReadOnlyList<ApprovedEntry>> ApprovedOnAsync(
        IReadOnlyCollection<Guid> projectIds, CancellationToken cancellationToken) =>
        projectIds.Count == 0
            ? []

            // Java: backend/src/main/java/com/tcms/billing/ApprovedTimeFacts.java:173
            : await db.Database
                .SqlQueryRaw<ApprovedEntry>(ApprovedColumns + " ORDER BY e.spent_on, e.person_id", (object)projectIds.ToArray())
                .ToListAsync(cancellationToken);

    /// <summary>The hours a draft over this window may offer: approved, and on no issued invoice (019 D-b).</summary>
    public async Task<IReadOnlyList<ApprovedEntry>> DraftableOnAsync(
        IReadOnlyCollection<Guid> projectIds, DateOnly from, DateOnly to, CancellationToken cancellationToken) =>
        projectIds.Count == 0
            ? []

            // Java: backend/src/main/java/com/tcms/billing/ApprovedTimeFacts.java:196
            : await db.Database
                .SqlQueryRaw<ApprovedEntry>(
                    ApprovedColumns + """

                        AND e.spent_on BETWEEN {1} AND {2}
                        AND NOT EXISTS (SELECT 1 FROM invoice_line_entry b WHERE b.time_entry_id = e.id)
                      ORDER BY e.spent_on, e.person_id
                    """,
                    projectIds.ToArray(), from, to)
                .ToListAsync(cancellationToken);

    /// <summary>
    /// Hours in the window whose period is not approved, by person. A statement of its own, so that approved and pending hours are
    /// never summed together (016 D-d).
    /// </summary>
    public async Task<IReadOnlyList<PersonHours>> UnapprovedOnAsync(
        IReadOnlyCollection<Guid> projectIds, DateOnly from, DateOnly to, CancellationToken cancellationToken) =>
        projectIds.Count == 0
            ? []

            // Java: backend/src/main/java/com/tcms/billing/ApprovedTimeFacts.java:218
            : await db.Database
                .SqlQueryRaw<PersonHours>(
                    """
                    SELECT e.person_id AS "PersonId", COALESCE(SUM(e.hours), 0) AS "Hours"
                      FROM time_entry e
                      JOIN timesheet_period p ON p.id = e.period_id
                     WHERE e.subject_type = 'ISSUE'
                       AND e.project_id = ANY({0})
                       AND p.state <> 'APPROVED'
                       AND e.spent_on BETWEEN {1} AND {2}
                     GROUP BY e.person_id
                    """,
                    projectIds.ToArray(), from, to)
                .ToListAsync(cancellationToken);

    /// <summary>The approved hours of each project, the burn's numerator; a project with none has no entry.</summary>
    public async Task<IReadOnlyDictionary<Guid, decimal>> ApprovedHoursOnAsync(
        IReadOnlyCollection<Guid> projectIds, CancellationToken cancellationToken)
    {
        if (projectIds.Count == 0)
        {
            return new Dictionary<Guid, decimal>();
        }

        // Java: backend/src/main/java/com/tcms/billing/ApprovedTimeFacts.java:280
        return await db.Database
            .SqlQueryRaw<ProjectHours>(
                """
                SELECT e.project_id AS "ProjectId", COALESCE(SUM(e.hours), 0) AS "Hours"
                  FROM time_entry e
                  JOIN timesheet_period p ON p.id = e.period_id
                 WHERE e.subject_type = 'ISSUE'
                   AND e.project_id = ANY({0})
                   AND p.state = 'APPROVED'
                 GROUP BY e.project_id
                """,
                (object)projectIds.ToArray())
            .ToDictionaryAsync(row => row.ProjectId, row => row.Hours, cancellationToken);
    }
}

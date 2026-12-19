using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy.Persistence;

namespace Tcms.Staffing;

/// <summary>
/// The one file in this module that names a table of another module (plan 032 D7). Read-only: hours have one writer, <c>time</c>,
/// and a second would leave a utilisation figure that stops matching its timesheet with no error. The statement carries no company
/// predicate — RLS is the company — and decides nothing about who may see a person; that is the caller's gate.
/// </summary>
internal sealed class TimeFacts(TcmsDbContext db)
{
    /// <summary>APPROVED hours alone (016 D-d), by person; a person with none has no entry.</summary>
    public async Task<IReadOnlyDictionary<Guid, decimal>> ApprovedHoursByAsync(
        IReadOnlyCollection<Guid> personIds, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        if (personIds.Count == 0)
        {
            return new Dictionary<Guid, decimal>();
        }

        // Java: backend/src/main/java/com/tcms/staffing/TimeFacts.java:66
        return await db.Database
            .SqlQueryRaw<ApprovedHours>(
                """
                SELECT e.person_id AS "PersonId", COALESCE(SUM(e.hours), 0) AS "Hours"
                  FROM time_entry e
                  JOIN timesheet_period p ON p.id = e.period_id
                 WHERE e.person_id = ANY({0})
                   AND e.spent_on BETWEEN {1} AND {2}
                   AND p.state = 'APPROVED'
                 GROUP BY e.person_id
                """,
                personIds.ToArray(), from, to)
            .ToDictionaryAsync(row => row.PersonId, row => row.Hours, cancellationToken);
    }
}

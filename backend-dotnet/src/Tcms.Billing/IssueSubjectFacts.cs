using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy.Persistence;

namespace Tcms.Billing;

/// <summary>
/// The one file in this module that names the tracker's issue projection (plan 032 D7). Read-only. A deleted issue is included: an
/// hour logged against it was still worked. No statement carries a company predicate — RLS is the company.
/// </summary>
internal sealed class IssueSubjectFacts(TcmsDbContext db)
{
    /// <summary>The subjects behind a set of ids, by id; an id naming nothing has no entry.</summary>
    public async Task<IReadOnlyDictionary<Guid, IssueSubject>> ByIdsAsync(
        IReadOnlyCollection<Guid> issueIds, CancellationToken cancellationToken)
    {
        if (issueIds.Count == 0)
        {
            return new Dictionary<Guid, IssueSubject>();
        }

        // Java: backend/src/main/java/com/tcms/billing/IssueSubjectFacts.java:81
        return await db.Database
            .SqlQueryRaw<IssueSubject>(
                """
                SELECT f.issue_id AS "IssueId", f.issue_key AS "IssueKey", f.title AS "Title"
                  FROM issue_fact f
                 WHERE f.issue_id = ANY({0})
                """,
                (object)issueIds.ToArray())
            .ToDictionaryAsync(row => row.IssueId, cancellationToken);
    }
}

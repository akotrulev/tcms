using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy.Persistence;

namespace Tcms.Time;

/// <summary>
/// The one file in this module that names a table of another module (plan 032 D7). Read-only: the tracker's issue projection has
/// one writer, the tracker's, and a second would leave two figures that disagree with no error. No statement carries a company
/// predicate — RLS is the company — and no method decides who may see an issue; that is the caller's gate.
/// </summary>
internal sealed class IssueFacts(TcmsDbContext db)
{
    private const string SubjectColumns = """
        SELECT f.issue_id AS "IssueId", f.issue_key AS "IssueKey", f.title AS "Title", f.type_level AS "TypeLevel",
               f.project_id AS "ProjectId", p.name AS "ProjectName", f.estimate_hours AS "EstimateHours"
          FROM issue_fact f
          JOIN project p ON p.id = f.project_id
        """;

    /// <summary>The subject behind a key, or null when it names nothing this company has, or a deleted issue.</summary>
    public async Task<IssueSubject?> ByKeyAsync(string issueKey, CancellationToken cancellationToken) =>
        // Java: backend/src/main/java/com/tcms/time/IssueFacts.java:74
        (await db.Database
            .SqlQueryRaw<IssueSubject>(SubjectColumns + " WHERE f.issue_key = {0} AND f.deleted_at IS NULL", issueKey)
            .ToListAsync(cancellationToken))
        .FirstOrDefault();

    /// <summary>
    /// The subjects behind a set of ids, deleted issues included: an hour logged against an issue since deleted was still worked,
    /// and its row keeps its name. <see cref="ByKeyAsync"/> is what refuses a new entry against one.
    /// </summary>
    public async Task<IReadOnlyList<IssueSubject>> ByIdsAsync(
        IReadOnlyCollection<Guid> issueIds, CancellationToken cancellationToken) =>
        issueIds.Count == 0
            ? []

            // Java: backend/src/main/java/com/tcms/time/IssueFacts.java:96
            : await db.Database
                .SqlQueryRaw<IssueSubject>(SubjectColumns + " WHERE f.issue_id = ANY({0})", (object)issueIds.ToArray())
                .ToListAsync(cancellationToken);

    /// <summary>The live subjects behind a set of keys; a key naming nothing has no row.</summary>
    public async Task<IReadOnlyList<IssueSubject>> ByKeysAsync(
        IReadOnlyCollection<string> issueKeys, CancellationToken cancellationToken) =>
        issueKeys.Count == 0
            ? []

            // Java: backend/src/main/java/com/tcms/time/IssueFacts.java:116. The cast keeps the array one parameter.
            : await db.Database
                .SqlQueryRaw<IssueSubject>(
                    SubjectColumns + " WHERE f.issue_key = ANY({0}) AND f.deleted_at IS NULL", (object)issueKeys.ToArray())
                .ToListAsync(cancellationToken);

    /// <summary>The counted, live children of an epic, by key.</summary>
    public async Task<IReadOnlyList<EpicChildFact>> EpicChildrenAsync(Guid epicId, CancellationToken cancellationToken) =>
        // Java: backend/src/main/java/com/tcms/time/IssueFacts.java:133
        await db.Database
            .SqlQuery<EpicChildFact>($"""
                SELECT f.issue_id AS "IssueId", f.issue_key AS "IssueKey", f.title AS "Title",
                       f.estimate_hours AS "EstimateHours"
                  FROM issue_fact f
                 WHERE f.epic_id = {epicId}
                   AND f.counts_toward_completion
                   AND f.deleted_at IS NULL
                 ORDER BY f.issue_key
                """)
            .ToListAsync(cancellationToken);
}

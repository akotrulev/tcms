using Microsoft.EntityFrameworkCore;
using Npgsql;
using Tcms.Tenancy.Persistence;

namespace Tcms.Documentation;

/// <summary>
/// The Java <c>CatalogueFacts</c>: every read this module makes of other modules' tables for a link's source. The SQL is the Java's;
/// the only changes are the column aliases EF maps by and <c>IN (:ids)</c> written <c>= ANY(@ids)</c>. No company predicate, as in
/// the Java: row-level security is the company. The project predicate is what keeps a sibling project's keys off a page.
/// </summary>
internal sealed class CatalogueFacts(TcmsDbContext db)
{
    // backend/src/main/java/com/tcms/documentation/CatalogueFacts.java:112
    private const string Cases = """
        SELECT id AS "Id", key AS "Key", title AS "Title" FROM test_case
         WHERE project_id = @projectId
           AND id = ANY(@ids)
           AND deleted_at IS NULL
        """;

    // backend/src/main/java/com/tcms/documentation/CatalogueFacts.java:118
    private const string Suites = """
        SELECT id AS "Id", key AS "Key", name AS "Title" FROM suite
         WHERE project_id = @projectId
           AND id = ANY(@ids)
           AND deleted_at IS NULL
        """;

    // backend/src/main/java/com/tcms/documentation/CatalogueFacts.java:65
    private const string Issues = """
        SELECT i.id AS "Id", i.issue_key AS "Key", i.title AS "Title"
          FROM issue i
         WHERE i.project_id = @projectId
           AND i.id = ANY(@ids)
           AND i.deleted_at IS NULL
        """;

    // backend/src/main/java/com/tcms/documentation/CatalogueFacts.java:180
    private const string LastResults = """
        SELECT c.id AS "CaseId", h.last_status_kind AS "Kind"
          FROM test_case c
          JOIN case_health h ON h.case_id = c.id
         WHERE c.project_id = @projectId
           AND c.id = ANY(@ids)
           AND c.deleted_at IS NULL
           AND h.last_status_kind IS NOT NULL
        """;

    /// <summary>The live rows of <paramref name="projectId"/> among <paramref name="ids"/>, keyed by id; one that does not resolve is absent.</summary>
    public async Task<IReadOnlyDictionary<Guid, CatalogueRef>> ResolveAsync(
        Guid projectId, string sourceType, IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        var sql = sourceType switch
        {
            LinkSourceTypes.TestCase => Cases,
            LinkSourceTypes.Suite => Suites,
            LinkSourceTypes.Issue => Issues,
            _ => throw new InvalidOperationException($"doc_link.source_type holds '{sourceType}', which is not a source this module reads."),
        };
        var rows = await QueryAsync<CatalogueRef>(sql, projectId, ids, cancellationToken);
        return rows.ToDictionary(row => row.Id);
    }

    /// <summary>The one live row of <paramref name="projectId"/> with this id, or null: a sibling project's row is absent.</summary>
    public async Task<CatalogueRef?> FindAsync(Guid projectId, string sourceType, Guid id, CancellationToken cancellationToken) =>
        (await ResolveAsync(projectId, sourceType, [id], cancellationToken)).GetValueOrDefault(id);

    /// <summary>The kind of each case's last result; a case nobody has executed is absent.</summary>
    public async Task<IReadOnlyDictionary<Guid, string>> LastResultKindsAsync(
        Guid projectId, IReadOnlyCollection<Guid> caseIds, CancellationToken cancellationToken)
    {
        var rows = await QueryAsync<CaseResult>(LastResults, projectId, caseIds, cancellationToken);
        return rows.ToDictionary(row => row.CaseId, row => row.Kind);
    }

    private async Task<List<TRow>> QueryAsync<TRow>(
        string sql, Guid projectId, IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        await db.Database
            .SqlQueryRaw<TRow>(sql, new NpgsqlParameter<Guid>("projectId", projectId), new NpgsqlParameter<Guid[]>("ids", [.. ids]))
            .ToListAsync(cancellationToken);

    private sealed record CaseResult(Guid CaseId, string Kind);
}

/// <summary>A link's source as a page names it.</summary>
internal sealed record CatalogueRef(Guid Id, string Key, string Title);

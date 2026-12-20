using Microsoft.EntityFrameworkCore;
using Npgsql;
using Tcms.Tenancy.Persistence;

namespace Tcms.Documentation.Plans;

/// <summary>
/// The one place in this module that names an <c>execution</c> table — the Java <c>PlanFacts</c>. No company predicate, as there:
/// row-level security is the company. The project predicate is what keeps a sibling project's plan out.
/// </summary>
internal sealed class PlanFacts(TcmsDbContext db)
{
    // backend/src/main/java/com/tcms/documentation/PlanFacts.java:56
    private const string Exists = """
        SELECT 1 AS "Value" FROM test_plan
         WHERE id = @planId
           AND project_id = @projectId
         LIMIT 1
        """;

    // backend/src/main/java/com/tcms/documentation/PlanFacts.java:91
    private const string Live = """
        SELECT key AS "Key", name AS "Name" FROM test_plan
         WHERE id = @planId
           AND project_id = @projectId
           AND deleted_at IS NULL
         LIMIT 1
        """;

    // backend/src/main/java/com/tcms/documentation/PlanFacts.java:127
    private const string AnyKey = """
        SELECT key AS "Value" FROM test_plan
         WHERE id = @planId
           AND project_id = @projectId
         LIMIT 1
        """;

    /// <summary>Whether the id names a plan of this project, a deleted one included: its artifacts are still its artifacts.</summary>
    public async Task<bool> ExistsInProjectAsync(Guid projectId, Guid planId, CancellationToken cancellationToken) =>
        (await QueryAsync<int>(Exists, projectId, planId, cancellationToken)).Count > 0;

    /// <summary>Whether the id names a plan of this project that is not deleted: a document for a deleted plan is about nothing.</summary>
    public async Task<bool> IsLiveInProjectAsync(Guid projectId, Guid planId, CancellationToken cancellationToken) =>
        (await QueryAsync<PlanRef>(Live, projectId, planId, cancellationToken)).Count > 0;

    /// <summary>A plan's key, deleted plans included: a deleted plan still holds its page's subject.</summary>
    public async Task<string?> FindAnyKeyInProjectAsync(Guid projectId, Guid planId, CancellationToken cancellationToken) =>
        (await QueryAsync<string>(AnyKey, projectId, planId, cancellationToken)).FirstOrDefault();

    private async Task<List<TRow>> QueryAsync<TRow>(
        string sql, Guid projectId, Guid planId, CancellationToken cancellationToken) =>
        await db.Database
            .SqlQueryRaw<TRow>(sql, new NpgsqlParameter<Guid>("planId", planId), new NpgsqlParameter<Guid>("projectId", projectId))
            .ToListAsync(cancellationToken);

    private sealed record PlanRef(string Key, string Name);
}

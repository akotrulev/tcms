using Microsoft.EntityFrameworkCore;
using Npgsql;
using Tcms.Tenancy.Persistence;

namespace Tcms.Documentation.Artifacts;

/// <summary>
/// The one place in this module that names a <c>reporting</c> table — the Java <c>ReportFacts</c>. No company predicate, as there:
/// row-level security is the company.
/// </summary>
internal sealed class ReportFacts(TcmsDbContext db)
{
    // backend/src/main/java/com/tcms/documentation/ReportFacts.java:65
    private const string Rendered = """
        SELECT artifact_id AS "Value" FROM report_job
         WHERE id = @jobId
           AND project_id = @projectId
           AND artifact_id IS NOT NULL
         LIMIT 1
        """;

    /// <summary>What a report job of this project rendered; null for another project's job and for one that produced nothing.</summary>
    public async Task<Guid?> FindRenderedArtifactInProjectAsync(Guid projectId, Guid jobId, CancellationToken cancellationToken)
    {
        var rows = await db.Database
            .SqlQueryRaw<Guid>(Rendered, new NpgsqlParameter<Guid>("jobId", jobId), new NpgsqlParameter<Guid>("projectId", projectId))
            .ToListAsync(cancellationToken);
        return rows.Count == 0 ? null : rows[0];
    }
}

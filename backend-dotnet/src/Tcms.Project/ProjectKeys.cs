using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Project;

/// <summary>
/// The Java <c>ProjectKeys</c>: one <c>UPDATE … RETURNING</c> on the project's <c>project_key_sequence</c> row, which takes
/// the row lock for the caller's transaction and answers the prefix and the first reserved number together.
/// </summary>
internal sealed class ProjectKeys(TcmsDbContext db, ICompanyContext companyContext) : IProjectKeys
{
    public async Task<ProjectKeyAllocation> AllocateAsync(Guid projectId, int count, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        var companyId = companyContext.CompanyId ?? throw new CompanyContextMissingException();
        var rows = await db.Database.SqlQuery<ProjectKeyRow>($"""
            UPDATE project_key_sequence s SET next_value = s.next_value + {count}
              FROM project p
             WHERE s.company_id = {companyId}
               AND s.project_id = {projectId}
               AND p.id = s.project_id
            RETURNING p.key AS "Prefix", s.next_value - {count} AS "FirstValue"
            """).ToListAsync(cancellationToken);
        if (rows is not [var row])
        {
            throw new InvalidOperationException(
                $"Project {projectId} has no issue key counter in company {companyId}. Either the project is not visible in "
                + "this company, or it predates V2 and the backfill missed it — tcms_seed_project_defaults creates the row and "
                + "is idempotent.");
        }

        return new ProjectKeyAllocation(row.Prefix, row.FirstValue, count);
    }
}

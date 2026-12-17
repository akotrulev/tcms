using Microsoft.EntityFrameworkCore;
using Tcms.Repository.Suites;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using CaseView = Tcms.Http.Contract.TestCase;
using TestCaseRow = Tcms.Repository.Persistence.TestCase;

namespace Tcms.Repository.Cases;

/// <summary>
/// One whole case, behind both path segments as gates — the Java <c>CaseDetailService</c>. The 404 covers three failures
/// alike: an unreachable project, a case that does not exist, and a case in another project of the company. Telling them apart
/// turns <c>/projects/{granted}/cases/{id}</c> into a probe for case ids elsewhere in the company. <c>caseId</c> is a UUID and
/// never a display key: <c>TC-1</c> is company-scoped, and so guessable.
/// </summary>
internal sealed class CaseDetailService(TcmsDbContext db, ProjectScope scope, CaseRenderer renderer, ICompanyContext company)
{
    public async Task<CaseView?> FindOneAsync(Guid userId, Guid projectId, Guid caseId, CancellationToken cancellationToken)
    {
        var companyId = company.CompanyId ?? throw new CompanyContextMissingException();
        if (!await scope.IsVisibleAsync(userId, projectId, cancellationToken))
        {
            return null;
        }

        var row = await LiveInProjectAsync(db, projectId, caseId, cancellationToken);
        return row is null
            ? null
            : await renderer.RenderAsync(companyId, projectId, row, await LiveSuites.OfProjectAsync(db, projectId, cancellationToken), cancellationToken);
    }

    /// <summary>The case, when it is live and in this project: the project predicate is what stops a two-segment path reading another project's case.</summary>
    internal static Task<TestCaseRow?> LiveInProjectAsync(TcmsDbContext db, Guid projectId, Guid caseId, CancellationToken cancellationToken) =>
        db.Set<TestCaseRow>().AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == caseId && row.ProjectId == projectId && row.DeletedAt == null, cancellationToken);
}

using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Repository.Persistence;
using Tcms.Repository.Suites;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Repository.Cases;

/// <summary>
/// A case's version history, newest first — the Java <c>CaseVersionService</c>. <c>[]</c> is not a 404: every case authored
/// before the edit endpoint existed has no version rows, an ordinary state of a readable case. Null is the bodiless 404 for the
/// three unreachable reasons alike.
/// </summary>
internal sealed class CaseVersionService(TcmsDbContext db, ProjectScope scope, CaseOwners owners, ICompanyContext company)
{
    public async Task<IReadOnlyList<EntityVersion>?> FindForCaseAsync(
        Guid userId, Guid projectId, Guid caseId, CancellationToken cancellationToken)
    {
        var companyId = company.CompanyId ?? throw new CompanyContextMissingException();
        if (!await scope.IsVisibleAsync(userId, projectId, cancellationToken)
            || await CaseDetailService.LiveInProjectAsync(db, projectId, caseId, cancellationToken) is not { } row)
        {
            return null;
        }

        var versions = await db.Set<TestCaseVersion>().AsNoTracking()
            .Where(version => version.CaseId == row.Id)
            .OrderByDescending(version => version.VersionNo)
            .ToListAsync(cancellationToken);
        var authors = await owners.ResolveAsync(companyId, [.. versions.Select(version => version.CreatedBy).OfType<Guid>().Distinct()], cancellationToken);
        return [.. versions.Select(version => new EntityVersion(
            version.ChangeComment, Wire.Instant(version.CreatedAt), authors[version.CreatedBy], version.Pinned, version.VersionNo))];
    }
}

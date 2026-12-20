using Microsoft.EntityFrameworkCore;
using Tcms.Project;
using Tcms.Repository.Persistence;
using Tcms.Tenancy.Persistence;

namespace Tcms.Repository;

/// <summary>
/// The Java <c>CaseReviewSubjects</c>: a test case as a notice names it, its key and title. Resolves through the live
/// rows of the project only, so a deleted case answers "no such artifact" rather than a row nobody may act on.
/// </summary>
internal sealed class CaseReviewSubjects(TcmsDbContext db) : IReviewSubjectDirectory
{
    public ReviewSubjectType SubjectType => ReviewSubjectType.Case;

    public async Task<ReviewSubject?> DescribeAsync(Guid projectId, Guid subjectId, CancellationToken cancellationToken) =>
        await Live(projectId, subjectId).SingleOrDefaultAsync(cancellationToken);

    internal IQueryable<ReviewSubject> Live(Guid projectId, Guid subjectId) =>
        db.Set<TestCase>()
            .AsNoTracking()
            .Where(found => found.Id == subjectId && found.ProjectId == projectId && found.DeletedAt == null)
            .Select(found => new ReviewSubject(found.Key, found.Title));
}

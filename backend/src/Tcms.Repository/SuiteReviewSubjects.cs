using Microsoft.EntityFrameworkCore;
using Tcms.Project;
using Tcms.Repository.Persistence;
using Tcms.Tenancy.Persistence;

namespace Tcms.Repository;

/// <summary>
/// The Java <c>SuiteReviewSubjects</c>: a suite as a notice names it. A suite's own words live in <c>name</c> where a
/// case's live in <c>title</c>; the port calls both the title. Live rows of the project only, as <see cref="CaseReviewSubjects"/>.
/// </summary>
internal sealed class SuiteReviewSubjects(TcmsDbContext db) : IReviewSubjectDirectory
{
    public ReviewSubjectType SubjectType => ReviewSubjectType.Suite;

    public async Task<ReviewSubject?> DescribeAsync(Guid projectId, Guid subjectId, CancellationToken cancellationToken) =>
        await Live(projectId, subjectId).SingleOrDefaultAsync(cancellationToken);

    internal IQueryable<ReviewSubject> Live(Guid projectId, Guid subjectId) =>
        db.Set<Suite>()
            .AsNoTracking()
            .Where(found => found.Id == subjectId && found.ProjectId == projectId && found.DeletedAt == null)
            .Select(found => new ReviewSubject(found.Key, found.Name));
}

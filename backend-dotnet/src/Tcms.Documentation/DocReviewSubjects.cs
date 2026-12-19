using Microsoft.EntityFrameworkCore;
using Tcms.Documentation.Persistence;
using Tcms.Project;
using Tcms.Tenancy.Persistence;

namespace Tcms.Documentation;

/// <summary>The Java <c>DocReviewSubjects</c>: a live page of the project as a review notice names it.</summary>
internal sealed class DocReviewSubjects(TcmsDbContext db) : IReviewSubjectDirectory
{
    public ReviewSubjectType SubjectType => ReviewSubjectType.Doc;

    public async Task<ReviewSubject?> DescribeAsync(Guid projectId, Guid subjectId, CancellationToken cancellationToken) =>
        await Live(projectId, subjectId).SingleOrDefaultAsync(cancellationToken);

    internal IQueryable<ReviewSubject> Live(Guid projectId, Guid subjectId) =>
        db.Set<DocPage>()
            .AsNoTracking()
            .Where(found => found.Id == subjectId && found.ProjectId == projectId && found.DeletedAt == null)
            .Select(found => new ReviewSubject(found.Key, found.Title));
}

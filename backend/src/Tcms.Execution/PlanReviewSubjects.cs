using Microsoft.EntityFrameworkCore;
using Tcms.Execution.Persistence;
using Tcms.Project;
using Tcms.Tenancy.Persistence;

namespace Tcms.Execution;

/// <summary>The Java <c>PlanReviewSubjects</c>: a live plan of the project as a review notice names it, its name as the title.</summary>
internal sealed class PlanReviewSubjects(TcmsDbContext db) : IReviewSubjectDirectory
{
    public ReviewSubjectType SubjectType => ReviewSubjectType.Plan;

    public async Task<ReviewSubject?> DescribeAsync(Guid projectId, Guid subjectId, CancellationToken cancellationToken) =>
        await Live(projectId, subjectId).SingleOrDefaultAsync(cancellationToken);

    internal IQueryable<ReviewSubject> Live(Guid projectId, Guid subjectId) =>
        db.Set<TestPlan>()
            .AsNoTracking()
            .Where(found => found.Id == subjectId && found.ProjectId == projectId && found.DeletedAt == null)
            .Select(found => new ReviewSubject(found.Key, found.Name));
}

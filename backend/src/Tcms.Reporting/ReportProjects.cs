using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy.Persistence;
using ProjectEntity = Tcms.Project.Persistence.Project;

namespace Tcms.Reporting;

/// <summary>How a report names the project it is about.</summary>
internal static class ReportProjects
{
    /// <summary>
    /// <c>KEY — Name</c>, or null when the project cannot be read. That is no reason to fail a report that is otherwise
    /// correct, so the caller prints what it prints for a missing value.
    /// </summary>
    public static Task<string?> ProjectLabelAsync(this TcmsDbContext db, Guid projectId, CancellationToken cancellationToken) =>
        db.Set<ProjectEntity>().AsNoTracking()
            .Where(project => project.Id == projectId)
            .Select(project => project.Key + " — " + project.Name)
            .SingleOrDefaultAsync(cancellationToken);
}

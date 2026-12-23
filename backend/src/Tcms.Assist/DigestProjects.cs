using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy.Persistence;
using ProjectEntity = Tcms.Project.Persistence.Project;

namespace Tcms.Assist;

/// <summary>The project a digest is asked of, as the asker's company has it.</summary>
internal sealed class DigestProjects(TcmsDbContext db)
{
    /// <returns>Its key, or null when the company has no such project.</returns>
    public Task<string?> KeyOfAsync(Guid projectId, CancellationToken cancellationToken) =>
        db.Set<ProjectEntity>()
            .Where(project => project.Id == projectId)
            .Select(project => (string?)project.Key)
            .SingleOrDefaultAsync(cancellationToken);
}

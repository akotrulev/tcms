using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy.Persistence;
using ProjectEntity = Tcms.Project.Persistence.Project;

namespace Tcms.Integration.Notifications;

/// <inheritdoc />
internal sealed class NotificationProjects(TcmsDbContext db) : INotificationProjects
{
    public async Task<string> NameOfAsync(Guid projectId, CancellationToken cancellationToken) =>
        await db.Set<ProjectEntity>().AsNoTracking()
            .Where(project => project.Id == projectId)
            .Select(project => project.Name)
            .FirstOrDefaultAsync(cancellationToken)
        ?? "an unknown project";
}

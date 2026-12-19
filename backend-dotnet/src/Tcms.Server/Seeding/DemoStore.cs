using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy.Persistence;
using ProjectEntity = Tcms.Project.Persistence.Project;

namespace Tcms.Server.Seeding;

internal sealed class DemoStore(TcmsDbContext db) : IDemoStore
{
    public Task<Guid?> ProjectIdByKeyAsync(string key, CancellationToken cancellationToken) =>
        db.Set<ProjectEntity>().AsNoTracking()
            .Where(project => project.Key == key)
            .Select(project => (Guid?)project.Id)
            .SingleOrDefaultAsync(cancellationToken);

    public void Forget() => db.ChangeTracker.Clear();
}

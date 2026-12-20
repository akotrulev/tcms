using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy.Persistence;
using CaseStatusEntity = Tcms.Project.Persistence.CaseStatus;
using IssueEntity = Tcms.Tracker.Persistence.Issue;
using ProjectEntity = Tcms.Project.Persistence.Project;
using TestCaseEntity = Tcms.Repository.Persistence.TestCase;

namespace Tcms.Server.Seeding;

internal sealed class DemoStore(TcmsDbContext db) : IDemoStore
{
    public Task<Guid?> ProjectIdByKeyAsync(string key, CancellationToken cancellationToken) =>
        db.Set<ProjectEntity>().AsNoTracking()
            .Where(project => project.Key == key)
            .Select(project => (Guid?)project.Id)
            .SingleOrDefaultAsync(cancellationToken);

    public Task<bool> HasLiveCasesAsync(Guid projectId, CancellationToken cancellationToken) =>
        db.Set<TestCaseEntity>().AsNoTracking()
            .AnyAsync(found => found.ProjectId == projectId && found.DeletedAt == null, cancellationToken);

    public async Task<IReadOnlyDictionary<string, Guid>> ResultStatusIdsAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var statuses = await db.Set<CaseStatusEntity>().AsNoTracking()
            .Where(status => status.ProjectId == projectId)
            .OrderBy(status => status.Position).ThenBy(status => status.Name).ThenBy(status => status.Id)
            .Select(status => new { status.Name, status.Id })
            .ToListAsync(cancellationToken);
        return statuses.DistinctBy(status => status.Name)
            .ToDictionary(status => status.Name, status => status.Id, StringComparer.Ordinal);
    }

    public Task MarkBlockedAsync(string issueKey, string reason, Guid userId, DateTimeOffset now, CancellationToken cancellationToken) =>
        db.Set<IssueEntity>()
            .Where(issue => issue.IssueKey == issueKey)
            .ExecuteUpdateAsync(
                set => set
                    .SetProperty(issue => issue.BlockedAt, now.UtcDateTime)
                    .SetProperty(issue => issue.BlockedReason, reason)
                    .SetProperty(issue => issue.BlockedBy, userId),
                cancellationToken);

    public void Forget() => db.ChangeTracker.Clear();
}

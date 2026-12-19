using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Issues;
using IssueWatcherRow = Tcms.Tracker.Persistence.IssueWatcher;

namespace Tcms.Tracker.Comments;

/// <summary>
/// Following an issue — the Java <c>WatcherService</c>. The request says which state the person wants, so it is idempotent both
/// ways. Watching is not editing: every role holds <c>issue:read</c>.
/// </summary>
internal sealed class WatcherService(
    TcmsDbContext db, ProjectScope scope, IssueViews views, ICompanyContext companyContext, TimeProvider time)
{
    private const string ReadIssue = "issue:read";

    /// <summary>Answers with the watchers as they are afterwards.</summary>
    public async Task<TrackerGate<IReadOnlyList<UserRef>>> SetWatchingAsync(
        Guid userId, string key, bool watching, CancellationToken cancellationToken)
    {
        if (await db.LiveByKeyAsync(key, cancellationToken) is not { } issue)
        {
            return new TrackerGate<IReadOnlyList<UserRef>>.Unreachable();
        }

        return await scope.GatedAsync(
            userId, issue.ProjectId, ReadIssue,
            async _ =>
            {
                var following = db.Set<IssueWatcherRow>()
                    .Where(watcher => watcher.IssueId == issue.Id && watcher.UserId == userId);
                if (!watching)
                {
                    await following.ExecuteDeleteAsync(cancellationToken);
                }
                else if (!await following.AnyAsync(cancellationToken))
                {
                    var companyId = companyContext.CompanyId ?? throw new CompanyContextMissingException();
                    db.Add(IssueWatcherRow.Follow(companyId, issue.Id, userId, time.GetUtcNow()));
                    await db.SaveChangesAsync(cancellationToken);
                }

                return await views.WatchersOfAsync(issue.Id, cancellationToken);
            },
            cancellationToken);
    }
}

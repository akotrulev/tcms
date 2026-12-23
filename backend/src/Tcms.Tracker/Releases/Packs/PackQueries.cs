using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Issues;
using IssueRow = Tcms.Tracker.Persistence.Issue;
using ReleasePackEntryRow = Tcms.Tracker.Persistence.ReleasePackEntry;
using ReleaseRow = Tcms.Tracker.Persistence.Release;

namespace Tcms.Tracker.Releases.Packs;

/// <summary>The rows behind a part's issues and their entries, each in one query.</summary>
internal static class PackQueries
{
    /// <summary>The rows of the issues the release page listed, by key.</summary>
    public static async Task<IReadOnlyDictionary<string, IssueRow>> PackIssueRowsAsync(
        this TcmsDbContext db, ReleaseRow release, IReadOnlyList<ReleaseIssue> listed, CancellationToken cancellationToken)
    {
        var keys = listed.Select(issue => issue.Key).ToList();
        return await db.LiveIssues().AsNoTracking()
            .Where(issue => issue.ProjectId == release.ProjectId && keys.Contains(issue.IssueKey))
            .ToDictionaryAsync(issue => issue.IssueKey, StringComparer.Ordinal, cancellationToken);
    }

    /// <summary>The entries the release has for these issues, by issue.</summary>
    public static async Task<IReadOnlyDictionary<Guid, ReleasePackEntryRow>> PackEntriesAsync(
        this TcmsDbContext db, Guid releaseId, IEnumerable<IssueRow> issues, CancellationToken cancellationToken)
    {
        var ids = issues.Select(issue => issue.Id).ToList();
        return await db.Set<ReleasePackEntryRow>().AsNoTracking()
            .Where(entry => entry.ReleaseId == releaseId && ids.Contains(entry.IssueId))
            .ToDictionaryAsync(entry => entry.IssueId, cancellationToken);
    }
}

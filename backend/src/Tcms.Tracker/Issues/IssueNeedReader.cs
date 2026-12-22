using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Releases;
using DependencyRow = Tcms.Tracker.Persistence.IssueDependency;
using IssueRow = Tcms.Tracker.Persistence.Issue;
using IssueStatusRow = Tcms.Tracker.Persistence.IssueStatus;
using IssueTypeEntity = Tcms.Tracker.Persistence.IssueType;
using ReleaseRow = Tcms.Tracker.Persistence.Release;
using StackRow = Tcms.Tracker.Persistence.Stack;

namespace Tcms.Tracker.Issues;

/// <summary>
/// The one read of needs, so which links exist to readers is written once: both ends live and neither an epic. Ungated: the caller
/// has passed the project gate, and both ends of a link are of one project.
/// </summary>
internal sealed class IssueNeedReader(TcmsDbContext db)
{
    /// <summary>The needs with an end among <paramref name="issueIds"/>, in the same few queries however many are asked.</summary>
    public async Task<IssueNeeds> ReadAsync(IReadOnlyCollection<Guid> issueIds, CancellationToken cancellationToken)
    {
        if (issueIds.Count == 0)
        {
            return IssueNeeds.None;
        }

        var epic = nameof(IssueLevel.EPIC);
        var shown = db.LiveIssues().AsNoTracking()
            .Where(issue => db.Set<IssueTypeEntity>().Any(type => type.Id == issue.TypeId && type.Level != epic));
        var links = await (
                from link in db.Set<DependencyRow>().AsNoTracking()
                where issueIds.Contains(link.IssueId) || issueIds.Contains(link.NeedsIssueId)
                join needing in shown on link.IssueId equals needing.Id
                join needed in shown on link.NeedsIssueId equals needed.Id
                select new { Needing = needing, Needed = needed })
            .ToListAsync(cancellationToken);
        if (links.Count == 0)
        {
            return IssueNeeds.None;
        }

        var ends = links.SelectMany(link => new[] { link.Needing, link.Needed }).ToList();
        var releases = await ReleasesAsync(ends, cancellationToken);
        var failed = await db.FailedInAsync(ends.Select(issue => issue.Id).ToList(), releases.Keys.ToList(), cancellationToken);
        return new IssueNeeds(
            links.Select(link => new Need(EndOf(link.Needing, releases, failed), EndOf(link.Needed, releases, failed))).ToList(),
            await StatusesAsync(ends, cancellationToken),
            await StacksAsync(ends, cancellationToken));
    }

    private static NeedEnd EndOf(
        IssueRow issue,
        IReadOnlyDictionary<Guid, ReleaseRow> releases,
        IReadOnlySet<(Guid ReleaseId, Guid IssueId)> failed)
    {
        var release = issue.ReleaseId is { } id ? releases.GetValueOrDefault(id) : null;
        return new NeedEnd(issue, release, release is not null && failed.Contains((release.Id, issue.Id)));
    }

    private async Task<IReadOnlyDictionary<Guid, ReleaseRow>> ReleasesAsync(
        IReadOnlyList<IssueRow> ends, CancellationToken cancellationToken)
    {
        var wanted = ends.Select(issue => issue.ReleaseId).OfType<Guid>().Distinct().ToList();
        return await db.Set<ReleaseRow>().AsNoTracking()
            .Where(release => wanted.Contains(release.Id))
            .ToDictionaryAsync(release => release.Id, cancellationToken);
    }

    private async Task<IReadOnlyDictionary<Guid, IssueStatusRow>> StatusesAsync(
        IReadOnlyList<IssueRow> ends, CancellationToken cancellationToken)
    {
        var wanted = ends.Select(issue => issue.StatusId).Distinct().ToList();
        return await db.Set<IssueStatusRow>().AsNoTracking()
            .Where(status => wanted.Contains(status.Id))
            .ToDictionaryAsync(status => status.Id, cancellationToken);
    }

    private async Task<IReadOnlyDictionary<Guid, StackRef>> StacksAsync(
        IReadOnlyList<IssueRow> ends, CancellationToken cancellationToken)
    {
        var wanted = ends.Select(issue => issue.StackId).OfType<Guid>().Distinct().ToList();
        return await db.Set<StackRow>().AsNoTracking()
            .Where(stack => wanted.Contains(stack.Id))
            .ToDictionaryAsync(stack => stack.Id, stack => new StackRef(stack.Id, stack.Name), cancellationToken);
    }
}

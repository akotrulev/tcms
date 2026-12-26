using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Issues;
using IssueRow = Tcms.Tracker.Persistence.Issue;
using ReleaseCheckRow = Tcms.Tracker.Persistence.ReleaseCheck;
using ReleaseRow = Tcms.Tracker.Persistence.Release;

namespace Tcms.Tracker.Releases;

/// <summary>The issues in a release: the ones it lists for testing, by number, and the tasks listed under each.</summary>
/// <param name="Listed">The counted set of the issues in the release (<see cref="CountedSet"/>).</param>
/// <param name="Tasks">The other issues in it, by the parent they are listed under.</param>
internal sealed record ReleaseIssues(IReadOnlyList<IssueRow> Listed, ILookup<Guid, IssueRow> Tasks)
{
    public static async Task<ReleaseIssues> ReadAsync(TcmsDbContext db, ReleaseRow release, CancellationToken cancellationToken) =>
        (await ReadEachAsync(db, [release], cancellationToken))[release.Id];

    /// <summary>The issues of each release, by release id, in two queries whatever their number. The releases are of one project.</summary>
    public static async Task<IReadOnlyDictionary<Guid, ReleaseIssues>> ReadEachAsync(
        TcmsDbContext db, IReadOnlyCollection<ReleaseRow> releases, CancellationToken cancellationToken)
    {
        var listedIds = await db.InReleaseIdsAsync(releases, cancellationToken);
        var releaseIds = releases.Select(release => release.Id).ToList();
        var projectIds = releases.Select(release => release.ProjectId).Distinct().ToList();
        var included = (await db.LiveIssues().AsNoTracking()
                .Where(issue => projectIds.Contains(issue.ProjectId)
                    && issue.ReleaseId != null
                    && releaseIds.Contains(issue.ReleaseId.Value)
                    && issue.ReleaseIncludedAt != null)
                .OrderBy(issue => issue.KeySeq)
                .ToListAsync(cancellationToken))
            .ToLookup(issue => issue.ReleaseId.GetValueOrDefault());
        return releases.ToDictionary(release => release.Id, release => Of(listedIds[release.Id], included[release.Id]));
    }

    private static ReleaseIssues Of(IEnumerable<Guid> listedIds, IEnumerable<IssueRow> included)
    {
        var listed = listedIds.ToHashSet();
        return new ReleaseIssues(
            included.Where(issue => listed.Contains(issue.Id)).ToList(),
            included.Where(issue => !listed.Contains(issue.Id)).ToLookup(issue => issue.ParentId.GetValueOrDefault()));
    }

    /// <summary>The listed issues' ids and their tasks'.</summary>
    public IReadOnlyList<Guid> AllIds() => Listed.Concat(Tasks.SelectMany(under => under)).Select(issue => issue.Id).ToList();

    /// <summary>Each listed issue with its test state in the release and whether it must pass.</summary>
    /// <param name="verdicts">The current verdict in the release of each issue that has one.</param>
    public IReadOnlyList<IssueForTesting> ForTesting(
        IReadOnlyDictionary<Guid, ReleaseCheckRow> verdicts, IssueCatalogue catalogue) =>
        Listed
            .Select(issue => new IssueForTesting(
                issue.Id,
                issue.IssueKey,
                issue.KeySeq,
                TestStateRules.StateOf(
                    verdicts.GetValueOrDefault(issue.Id)?.AsLatest(),
                    IssueCatalogue.KindOf(catalogue.Statuses[issue.StatusId]),
                    issue.StatusEnteredAt),
                issue.MustTest || Tasks[issue.Id].Any(task => task.MustTest)))
            .ToList();
}

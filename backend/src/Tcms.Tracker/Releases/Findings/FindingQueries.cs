using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Issues;
using ReleaseFindingRow = Tcms.Tracker.Persistence.ReleaseFinding;

namespace Tcms.Tracker.Releases.Findings;

/// <summary>A finding's mark, with the issue it was found in so that a list of issues can place it.</summary>
internal sealed record PlacedFinding(Guid? FoundInIssueId, FindingMark Mark);

/// <summary>Findings as another page names them (plan 046). Ungated: the caller has passed the project gate.</summary>
internal static class FindingQueries
{
    /// <summary>The number each of the findings has in its release.</summary>
    public static async Task<IReadOnlyDictionary<Guid, int>> FindingNumbersAsync(
        this TcmsDbContext db, IReadOnlyList<Guid> findingIds, CancellationToken cancellationToken) =>
        findingIds.Count == 0
            ? new Dictionary<Guid, int>()
            : await db.Set<ReleaseFindingRow>().AsNoTracking()
                .Where(finding => findingIds.Contains(finding.Id))
                .ToDictionaryAsync(finding => finding.Id, finding => finding.Number, cancellationToken);

    /// <summary>The findings <paramref name="of"/> picks, by number, in one read.</summary>
    public static async Task<IReadOnlyList<PlacedFinding>> FindingMarksAsync(
        this TcmsDbContext db, Expression<Func<ReleaseFindingRow, bool>> of, CancellationToken cancellationToken)
    {
        var live = db.LiveIssues();
        var found = await db.Set<ReleaseFindingRow>().AsNoTracking()
            .Where(of)
            .OrderBy(finding => finding.Number)
            .Select(finding => new
            {
                finding.Id,
                finding.ReleaseId,
                finding.Number,
                finding.Title,
                finding.Kind,
                finding.Status,
                finding.FoundInIssueId,
                IssueKey = live.Where(issue => issue.Id == finding.IssueId).Select(issue => issue.IssueKey).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);
        return found
            .Select(finding => new PlacedFinding(
                finding.FoundInIssueId,
                new FindingMark(
                    finding.Id, finding.IssueKey, Enum.Parse<FindingKind>(finding.Kind), finding.Number, finding.ReleaseId,
                    Enum.Parse<FindingStatus>(finding.Status), finding.Title)))
            .ToList();
    }
}

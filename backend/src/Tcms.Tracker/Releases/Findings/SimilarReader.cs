using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Issues;
using IssueRow = Tcms.Tracker.Persistence.Issue;
using ReleaseFindingRow = Tcms.Tracker.Persistence.ReleaseFinding;

namespace Tcms.Tracker.Releases.Findings;

/// <summary>
/// What may be the same defect as a finding (plan 046): issues logged from findings of the same found-in issue, the one the
/// reporter named, open issues whose title has a word of its title, and the other open findings on its found-in issue. No
/// done issue. Ungated: the caller has passed the project gate.
/// </summary>
internal sealed class SimilarReader(TcmsDbContext db, FindingReader reader)
{
    private const int Max = 5;
    private const int MinWord = 3;

    /// <summary>The <c>simple</c> configuration drops no stop words, so a title's every word of three or more counts.</summary>
    private const string Words = "simple";

    public async Task<SimilarToFinding> ReadAsync(ReleaseFindingRow finding, CancellationToken cancellationToken)
    {
        var catalogue = await IssueCatalogue.LoadAsync(db, [finding.ProjectId], cancellationToken);
        var done = catalogue.Statuses.Values
            .Where(status => IssueCatalogue.KindOf(status) == IssueStatusKind.DONE)
            .Select(status => status.Id)
            .ToList();
        var open = db.LiveIssues().AsNoTracking()
            .Where(issue => issue.ProjectId == finding.ProjectId && !done.Contains(issue.StatusId));
        var sameSource = await SameSourceAsync(open, finding, cancellationToken);
        var reporter = await open.Where(issue => issue.Id == finding.SameAsIssueId).ToListAsync(cancellationToken);
        var listed = sameSource.Concat(reporter).Select(issue => issue.Id).ToList();
        var epics = catalogue.Types.Values
            .Where(type => IssueCatalogue.LevelOf(type) == IssueLevel.EPIC)
            .Select(type => type.Id)
            .ToList();
        var byTitle = await ByTitleAsync(
            open.Where(issue => !epics.Contains(issue.TypeId) && !listed.Contains(issue.Id)), finding.Title,
            cancellationToken);
        var issues = Ranked(sameSource, reporter, byTitle)
            .Select(found => new SimilarIssue(
                found.Issue.IssueKey, found.Reason, catalogue.Statuses[found.Issue.StatusId].Name, found.Issue.Title))
            .ToList();
        return new SimilarToFinding(await OthersAsync(finding, cancellationToken), issues);
    }

    /// <summary>
    /// The title's words of three or more letters or digits, as a query any one of which matches, or null when it has none.
    /// Only letters and digits reach the query, so no title can write an operator into it.
    /// </summary>
    internal static string? QueryOf(string title)
    {
        var words = new string(title.Select(character => char.IsLetterOrDigit(character) ? character : ' ').ToArray())
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(word => word.Length >= MinWord)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        return words.Count == 0 ? null : string.Join(" | ", words);
    }

    /// <summary>At most five issues, each once, under the first reason that found it.</summary>
    internal static IReadOnlyList<(IssueRow Issue, SimilarReason Reason)> Ranked(
        IReadOnlyList<IssueRow> sameSource, IReadOnlyList<IssueRow> reporter, IReadOnlyList<IssueRow> byTitle) =>
        sameSource.Select(issue => (Issue: issue, Reason: SimilarReason.SAME_SOURCE))
            .Concat(reporter.Select(issue => (Issue: issue, Reason: SimilarReason.REPORTER)))
            .Concat(byTitle.Select(issue => (Issue: issue, Reason: SimilarReason.TITLE)))
            .DistinctBy(found => found.Issue.Id)
            .Take(Max)
            .ToList();

    private async Task<IReadOnlyList<IssueRow>> SameSourceAsync(
        IQueryable<IssueRow> open, ReleaseFindingRow finding, CancellationToken cancellationToken) =>
        finding.FoundInIssueId is not { } foundIn
            ? []
            : await open
                .Where(issue => db.Set<ReleaseFindingRow>()
                    .Any(other => other.FoundInIssueId == foundIn && other.IssueId == issue.Id))
                .OrderByDescending(issue => issue.KeySeq)
                .Take(Max)
                .ToListAsync(cancellationToken);

    private static async Task<IReadOnlyList<IssueRow>> ByTitleAsync(
        IQueryable<IssueRow> open, string title, CancellationToken cancellationToken) =>
        QueryOf(title) is not { } query
            ? []
            : await open
                .Where(issue => EF.Functions.ToTsVector(Words, issue.Title).Matches(EF.Functions.ToTsQuery(Words, query)))
                .OrderByDescending(issue => EF.Functions.ToTsVector(Words, issue.Title).Rank(EF.Functions.ToTsQuery(Words, query)))
                .ThenByDescending(issue => issue.KeySeq)
                .Take(Max)
                .ToListAsync(cancellationToken);

    private async Task<IReadOnlyList<FindingSummary>> OthersAsync(
        ReleaseFindingRow finding, CancellationToken cancellationToken)
    {
        if (finding.FoundInIssueId is not { } foundIn)
        {
            return [];
        }

        var others = await db.Set<ReleaseFindingRow>().AsNoTracking()
            .Where(other => other.ProjectId == finding.ProjectId
                && other.FoundInIssueId == foundIn
                && other.Id != finding.Id
                && other.Status == nameof(FindingStatus.OPEN))
            .OrderByDescending(other => other.CreatedAt).ThenByDescending(other => other.Id)
            .Take(Max)
            .ToListAsync(cancellationToken);
        return await reader.SummariesAsync(finding.ProjectId, others, cancellationToken);
    }
}

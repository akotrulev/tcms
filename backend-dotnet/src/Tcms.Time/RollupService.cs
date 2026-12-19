using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Time.Persistence;
using EntryRow = Tcms.Time.Persistence.TimeEntry;
using PeriodRow = Tcms.Time.Persistence.TimesheetPeriod;

namespace Tcms.Time;

/// <summary>
/// Maintains <c>issue_time_rollup</c> and serves the two grains a screen asks for. The table is restated inside the transaction
/// that moved the hours (016 D-h), never through the outbox: this module owns both sides, and the story panel has to be right the
/// moment Approve answers. The reads cost <c>issue:read</c>: they are questions about an issue.
/// </summary>
internal sealed class RollupService(
    TcmsDbContext db,
    ProjectScope scope,
    IssueFacts issues,
    ICompanyContext companyContext,
    TimeProvider time)
{
    private const string ReadIssue = "issue:read";

    public async Task<TimeOutcome<TimeRollup>> ForIssueAsync(Guid userId, string issueKey, CancellationToken cancellationToken)
    {
        if (await issues.ByKeyAsync(issueKey, cancellationToken) is not { } issue)
        {
            return new TimeOutcome<TimeRollup>.Missing();
        }

        return await RefusalAsync<TimeRollup>(userId, issue.ProjectId, cancellationToken)
            ?? new TimeOutcome<TimeRollup>.Written(
                RollupViews.Of(issue, (await StoredAsync([issue.IssueId], cancellationToken)).GetValueOrDefault(issue.IssueId)));
    }

    /// <summary>
    /// A row per readable key, in the order asked. An unreadable or unknown key is left out, never refused and never zero: the
    /// caller draws a column beside rows it already holds. The gate is asked once per project.
    /// </summary>
    public async Task<IReadOnlyList<TimeRollup>> ForIssuesAsync(
        Guid userId, IReadOnlyList<string> issueKeys, CancellationToken cancellationToken)
    {
        string[] asked = [.. issueKeys.Distinct(StringComparer.Ordinal)];
        var found = await issues.ByKeysAsync(asked, cancellationToken);
        var readable = new HashSet<Guid>();
        foreach (var projectId in found.Select(issue => issue.ProjectId).Distinct())
        {
            if (await scope.GateAsync(userId, projectId, ReadIssue, cancellationToken) == ProjectScope.Gate.Allowed)
            {
                readable.Add(projectId);
            }
        }

        var allowed = found.Where(issue => readable.Contains(issue.ProjectId))
            .ToDictionary(issue => issue.IssueKey, StringComparer.Ordinal);
        var stored = await StoredAsync([.. allowed.Values.Select(issue => issue.IssueId)], cancellationToken);
        return
        [
            .. asked.Where(allowed.ContainsKey)
                .Select(key => RollupViews.Of(allowed[key], stored.GetValueOrDefault(allowed[key].IssueId))),
        ];
    }

    /// <summary>A story's key here is a 404: an epic with no children and a story would otherwise render alike.</summary>
    public async Task<TimeOutcome<EpicTimeRollup>> ForEpicAsync(Guid userId, string epicKey, CancellationToken cancellationToken)
    {
        if (await issues.ByKeyAsync(epicKey, cancellationToken) is not { TypeLevel: "EPIC" } epic)
        {
            return new TimeOutcome<EpicTimeRollup>.Missing();
        }

        if (await RefusalAsync<EpicTimeRollup>(userId, epic.ProjectId, cancellationToken) is { } refusal)
        {
            return refusal;
        }

        var children = await issues.EpicChildrenAsync(epic.IssueId, cancellationToken);
        var stored = await StoredAsync([epic.IssueId, .. children.Select(child => child.IssueId)], cancellationToken);
        return new TimeOutcome<EpicTimeRollup>.Written(RollupViews.Epic(epic, children, stored));
    }

    /// <summary>
    /// Rewrites the rollup of each issue from the entries that exist now, so it cannot drift. Ungated: every caller has passed its
    /// own gate, saved its write and holds its transaction open. An issue with no entry left loses its row, since a row is a claim
    /// that hours were logged.
    /// </summary>
    public async Task RestateAsync(IReadOnlyCollection<Guid> issueIds, CancellationToken cancellationToken)
    {
        if (issueIds.Count == 0)
        {
            return;
        }

        Guid[] ids = [.. issueIds.Order()];

        // One restater per issue at a time, until commit. Two at once would each sum without the other's uncommitted hour and the
        // later write would lose it, or both would insert the row. Taken in id order, so two writers cannot deadlock.
        await db.Database.ExecuteSqlAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended('issue_time_rollup:' || id::text, 0)) FROM unnest({ids}) AS id",
            cancellationToken);
        var approvedState = nameof(TimesheetState.APPROVED);
        var issueSubject = nameof(TimeSubjectType.ISSUE);

        // Java: backend/src/main/java/com/tcms/time/TimeEntryRepository.java:38 and :49, both sums in one grouped read.
        var sums = (await db.Set<EntryRow>()
                .Where(entry => entry.SubjectType == issueSubject && ids.Contains(entry.SubjectId!.Value))
                .Join(
                    db.Set<PeriodRow>(),
                    entry => entry.PeriodId,
                    period => period.Id,
                    (entry, period) => new
                    {
                        IssueId = entry.SubjectId!.Value,
                        ProjectId = entry.ProjectId!.Value,
                        Approved = period.State == approvedState,
                        entry.Hours,
                    })
                .GroupBy(row => new { row.IssueId, row.ProjectId, row.Approved })
                .Select(group => new
                {
                    group.Key.IssueId,
                    group.Key.ProjectId,
                    group.Key.Approved,
                    Hours = group.Sum(row => row.Hours),
                })
                .ToListAsync(cancellationToken))
            .Select(row => new HoursOnIssue(row.IssueId, row.ProjectId, row.Approved, row.Hours))
            .ToLookup(row => row.IssueId);

        var stored = await db.Set<IssueTimeRollup>().Where(row => ids.Contains(row.IssueId))
            .ToDictionaryAsync(row => row.IssueId, cancellationToken);
        var companyId = companyContext.CompanyId ?? throw new CompanyContextMissingException();
        var now = time.GetUtcNow();
        foreach (var issueId in ids)
        {
            var hours = sums[issueId].ToList();
            var existing = stored.GetValueOrDefault(issueId);
            if (hours.Count == 0)
            {
                if (existing is not null)
                {
                    db.Remove(existing);
                }

                continue;
            }

            if (existing is null)
            {
                existing = IssueTimeRollup.Of(issueId, companyId);
                db.Add(existing);
            }

            existing.Restate(
                hours[0].ProjectId,
                hours.Where(row => row.Approved).Sum(row => row.Hours),
                hours.Where(row => !row.Approved).Sum(row => row.Hours),
                now);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<TimeOutcome<T>?> RefusalAsync<T>(Guid userId, Guid projectId, CancellationToken cancellationToken) =>
        await scope.GateAsync(userId, projectId, ReadIssue, cancellationToken) switch
        {
            ProjectScope.Gate.Unreachable => new TimeOutcome<T>.Missing(),
            ProjectScope.Gate.Denied => new TimeOutcome<T>.Forbidden(),
            _ => null,
        };

    private Task<Dictionary<Guid, IssueTimeRollup>> StoredAsync(
        IReadOnlyCollection<Guid> issueIds, CancellationToken cancellationToken) =>
        db.Set<IssueTimeRollup>().AsNoTracking()
            .Where(row => issueIds.Contains(row.IssueId))
            .ToDictionaryAsync(row => row.IssueId, cancellationToken);
}

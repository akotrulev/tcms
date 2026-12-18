using Microsoft.EntityFrameworkCore;
using Tcms.Execution.Persistence;
using Tcms.Http.Contract;
using Tcms.Tenancy.Persistence;
using CaseStatusView = Tcms.Http.Contract.CaseStatus;
using DefectLinkRow = Tcms.Execution.Persistence.DefectLink;
using DefectLinkView = Tcms.Http.Contract.DefectLink;
using TestExecutionRow = Tcms.Execution.Persistence.TestExecution;

namespace Tcms.Execution;

/// <summary>A run's checklist and its counts as the API serves them — the Java <c>ExecutionViews</c>.</summary>
internal sealed class ExecutionViews(TcmsDbContext db, ICaseFacts cases, ExecutionPeople people)
{
    /// <summary>
    /// The rows in case-key order, each reading as the version it pinned. A pin that does not resolve is served blank and last,
    /// so that one unreadable row does not take down the checklist.
    /// </summary>
    public async Task<IReadOnlyList<TestExecutionSummary>> RenderAsync(
        Guid companyId,
        IReadOnlyList<TestExecutionRow> rows,
        IReadOnlyDictionary<Guid, CaseStatusView> statuses,
        CancellationToken cancellationToken)
    {
        if (rows.Count == 0)
        {
            return [];
        }

        var pinned = await cases.PinnedCasesAsync([.. rows.Select(row => row.CaseVersionId).Distinct()], cancellationToken);
        Guid[] userIds = [.. rows.SelectMany(row => new[] { row.AssigneeId, row.ExecutedBy }).OfType<Guid>().Distinct()];
        var resolved = await people.ResolveAsync(companyId, userIds, cancellationToken);
        var defects = await DefectsByExecutionAsync([.. rows.Select(row => row.Id)], cancellationToken);
        // By case, not by execution: quarantine is a decision about the test.
        var quarantined = await cases.QuarantinedCaseIdsAsync([.. rows.Select(row => row.CaseId).Distinct()], cancellationToken);

        return
        [
            .. rows
                .OrderBy(row => pinned.GetValueOrDefault(row.CaseVersionId)?.KeySeq ?? long.MaxValue)
                .Select(row =>
                {
                    var pin = pinned.GetValueOrDefault(row.CaseVersionId);
                    return new TestExecutionSummary(
                        resolved[row.AssigneeId],
                        row.CaseId,
                        pin?.CaseKey ?? string.Empty,
                        pin?.Title ?? string.Empty,
                        pin?.VersionNo ?? 0,
                        defects[row.Id].ToList(),
                        row.DurationMs is { } duration ? checked((int)duration) : null,
                        Instant.Of(row.ExecutedAt),
                        resolved[row.ExecutedBy],
                        row.Id,
                        quarantined.Contains(row.CaseId),
                        row.StatusId is { } status ? statuses.GetValueOrDefault(status) : null);
                }),
        ];
    }

    /// <summary>
    /// How many executions stand at each kind. No verdict, <c>UNTESTED</c>, <c>RETEST</c> and <c>WIP</c> are all still owed one.
    /// </summary>
    public static ResultCounts Tally(
        IEnumerable<(Guid? StatusId, int Count)> groups, IReadOnlyDictionary<Guid, CaseStatusView> statuses)
    {
        int passed = 0, failed = 0, blocked = 0, skipped = 0, notRun = 0;
        foreach (var (statusId, count) in groups)
        {
            switch (statusId is { } id && statuses.TryGetValue(id, out var status) ? status.Kind : StatusKind.UNTESTED)
            {
                case StatusKind.PASSED:
                    passed += count;
                    break;
                case StatusKind.FAILED:
                    failed += count;
                    break;
                case StatusKind.BLOCKED:
                    blocked += count;
                    break;
                case StatusKind.SKIPPED:
                    skipped += count;
                    break;
                default:
                    notRun += count;
                    break;
            }
        }

        return new ResultCounts(blocked, failed, notRun, passed, skipped, passed + failed + blocked + skipped + notRun);
    }

    private async Task<ILookup<Guid, DefectLinkView>> DefectsByExecutionAsync(
        Guid[] executionIds, CancellationToken cancellationToken)
    {
        var links = await db.Set<DefectLinkRow>().AsNoTracking()
            .Where(link => link.ExecutionId != null && executionIds.Contains(link.ExecutionId.Value))
            .OrderBy(link => link.ExternalKey).ThenBy(link => link.Id)
            .ToListAsync(cancellationToken);
        return links.ToLookup(
            link => link.ExecutionId.GetValueOrDefault(),
            link => new DefectLinkView(link.ExternalKey, link.Id, link.Provider, link.StatusCache, link.Url));
    }
}

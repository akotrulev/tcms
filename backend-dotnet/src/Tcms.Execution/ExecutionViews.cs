using Microsoft.EntityFrameworkCore;
using Tcms.Execution.Attachments;
using Tcms.Execution.Defects;
using Tcms.Execution.Persistence;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Tenancy.Persistence;
using CaseStatusView = Tcms.Http.Contract.CaseStatus;
using DefectLinkRow = Tcms.Execution.Persistence.DefectLink;
using DefectLinkView = Tcms.Http.Contract.DefectLink;
using EvidenceView = Tcms.Http.Contract.Evidence;
using ExecutionView = Tcms.Http.Contract.TestExecution;
using TestExecutionRow = Tcms.Execution.Persistence.TestExecution;

namespace Tcms.Execution;

/// <summary>A run's checklist, its counts and one execution of it as the API serves them — the Java <c>ExecutionViews</c>.</summary>
internal sealed class ExecutionViews(
    TcmsDbContext db, ICaseFacts cases, ExecutionPeople people, EvidenceViews evidence)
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
    /// One execution as it is worked: the pinned version's steps and conditions with the verdicts and evidence recorded against
    /// them.
    /// </summary>
    public async Task<ExecutionView> DetailAsync(
        Guid companyId,
        TestExecutionRow row,
        IReadOnlyDictionary<Guid, CaseStatusView> statuses,
        CancellationToken cancellationToken)
    {
        var summary = (await RenderAsync(companyId, [row], statuses, cancellationToken))[0];
        var pin = (await cases.PinnedCasesAsync([row.CaseVersionId], cancellationToken)).GetValueOrDefault(row.CaseVersionId);
        var recorded = await db.Set<StepOutcome>().AsNoTracking()
            .Where(outcome => outcome.ExecutionId == row.Id)
            .ToDictionaryAsync(outcome => outcome.StepId, cancellationToken);
        var proof = await evidence.OfExecutionAsync(companyId, row.ProjectId, row.RunId, row.Id, cancellationToken);
        return new ExecutionView(
            summary.Assignee,
            summary.CaseId,
            summary.CaseKey,
            summary.CaseTitle,
            summary.CaseVersionNo,
            row.Comment,
            summary.Defects,
            summary.DurationMs,
            proof.OnExecution,
            summary.ExecutedAt,
            summary.ExecutedBy,
            summary.Id,
            checked((int)row.LockVersion),
            [.. (pin?.Postconditions ?? []).Select(Condition)],
            [.. (pin?.Preconditions ?? []).Select(Condition)],
            summary.Quarantined,
            row.ReleaseVersion,
            summary.Status,
            pin?.StepFormat ?? StepFormat.STRUCTURED,
            [.. (pin?.Steps ?? []).Select(step => Step(step, recorded, proof.ByStepResult))]);
    }

    /// <summary>
    /// How many executions stand at each kind. No verdict, <c>UNTESTED</c>, <c>RETEST</c> and <c>WIP</c> are all still owed one.
    /// </summary>
    public static ResultCounts Tally(
        IEnumerable<(Guid? StatusId, int Count)> groups, IReadOnlyDictionary<Guid, CaseStatusView> statuses) =>
        Tally(groups.Select(group => (KindOf(group.StatusId, statuses), group.Count)), notRun: 0);

    /// <summary>The same buckets over kinds already resolved, on top of <paramref name="notRun"/> cases that hold no row.</summary>
    public static ResultCounts Tally(IEnumerable<(StatusKind Kind, int Count)> groups, int notRun)
    {
        int passed = 0, failed = 0, blocked = 0, skipped = 0;
        foreach (var (kind, count) in groups)
        {
            switch (kind)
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

    /// <summary>A result's kind, never its status name: statuses are the project's own words.</summary>
    public static StatusKind KindOf(Guid? statusId, IReadOnlyDictionary<Guid, CaseStatusView> statuses) =>
        statusId is { } id && statuses.TryGetValue(id, out var status) ? status.Kind : StatusKind.UNTESTED;

    /// <summary>A step of the pinned version beside its current verdict. Every written snapshot names its steps' ids.</summary>
    internal static StepResult Step(
        PinnedStep step, Dictionary<Guid, StepOutcome> recorded, ILookup<Guid, EvidenceView>? proof = null)
    {
        var stepId = step.StepId ?? throw new InvalidOperationException($"A pinned step at position {step.Position} has no id.");
        var outcome = recorded.GetValueOrDefault(stepId);
        return new StepResult(
            step.Action,
            outcome?.Comment,
            step.DataTable,
            step.DocString,
            outcome is null || proof is null ? [] : [.. proof[outcome.Id]],
            step.ExpectedResult,
            step.Keyword is { } keyword ? ContractEnum.Parse<StepKeyword>(keyword) : null,
            step.Position,
            outcome?.StatusId,
            stepId,
            step.TestData);
    }

    /// <summary>
    /// A pinned condition. Only a suite's attachment can be declined and a pinned list is the case's own view, so the count the
    /// contract requires is zero.
    /// </summary>
    internal static CaseConditionRef Condition(PinnedCondition condition) =>
        new(
            condition.Body,
            condition.ConditionId,
            declineCount: 0,
            condition.Id ?? throw new InvalidOperationException($"A pinned condition at position {condition.Position} has no id."),
            condition.Inherited,
            condition.InheritedFrom,
            condition.Inline,
            condition.Position,
            condition.Title ?? throw new InvalidOperationException($"A pinned condition at position {condition.Position} has no title."));

    private async Task<ILookup<Guid, DefectLinkView>> DefectsByExecutionAsync(
        Guid[] executionIds, CancellationToken cancellationToken)
    {
        var links = await db.Set<DefectLinkRow>().AsNoTracking()
            .Where(link => link.ExecutionId != null && executionIds.Contains(link.ExecutionId.Value))
            .OrderBy(link => link.ExternalKey).ThenBy(link => link.Id)
            .ToListAsync(cancellationToken);
        return links.ToLookup(
            link => link.ExecutionId.GetValueOrDefault(),
            DefectLinkViews.Of);
    }
}

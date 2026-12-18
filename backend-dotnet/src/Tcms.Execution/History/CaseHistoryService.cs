using Microsoft.EntityFrameworkCore;
using Tcms.Execution.Defects;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using ApiTokenRow = Tcms.Identity.Persistence.ApiToken;
using CaseStatusView = Tcms.Http.Contract.CaseStatus;
using DefectLinkRow = Tcms.Execution.Persistence.DefectLink;
using DefectLinkView = Tcms.Http.Contract.DefectLink;
using EvidenceRow = Tcms.Execution.Persistence.Evidence;
using TestExecutionRow = Tcms.Execution.Persistence.TestExecution;
using TestPlanRow = Tcms.Execution.Persistence.TestPlan;
using TestRunRow = Tcms.Execution.Persistence.TestRun;

namespace Tcms.Execution.History;

/// <summary>
/// One case's execution history — the Java <c>CaseHistoryService</c>. Every entry reads as the version it pinned. A row nobody has
/// recorded is not history; a result of a deleted run is, and is marked. Unpaginated, as the contract declares.
/// </summary>
internal sealed class CaseHistoryService(
    TcmsDbContext db,
    ProjectScope scope,
    ICaseFacts cases,
    ResultStatuses statuses,
    ExecutionPeople people,
    ConfigurationService configurations,
    ICompanyContext companyContext)
{
    /// <summary>The colour of a result whose status is gone: the contract requires one and the rail draws it.</summary>
    private const string UnrecordedColor = "#9ca3af";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    /// <summary>Null (a 404) when the project or the case is not reachable through this path.</summary>
    /// <param name="userId">The reader.</param>
    /// <param name="projectId">The project the path names.</param>
    /// <param name="caseId">The case, which must be a live one of that project.</param>
    /// <param name="requested">What to cover.</param>
    /// <param name="versionNo">An explicit version, which wins over <paramref name="requested"/>.</param>
    /// <param name="cancellationToken">The request's.</param>
    public async Task<CaseHistoryResponse?> HistoryAsync(
        Guid userId,
        Guid projectId,
        Guid caseId,
        CaseHistoryScope requested,
        int? versionNo,
        CancellationToken cancellationToken)
    {
        if (!await scope.IsVisibleAsync(userId, projectId, cancellationToken)
            || await cases.CurrentVersionNoAsync(projectId, caseId, cancellationToken) is not { } currentVersionNo)
        {
            return null;
        }

        var pinnedVersion = versionNo ?? (requested == CaseHistoryScope.CURRENT_VERSION ? currentVersionNo : null);
        var byId = await statuses.ByIdAsync(projectId, cancellationToken);
        var rows = (await RowsAsync(projectId, caseId, byId, cancellationToken))
            .Where(row => pinnedVersion is null || row.Result.CaseVersionNo == pinnedVersion)
            .ToList();

        return new CaseHistoryResponse(
            CaseHistorySummaries.Of([.. rows.Select(row => row.Result)], currentVersionNo, pinnedVersion),
            await EntriesAsync(projectId, rows, byId, cancellationToken),
            await MarkersAsync(caseId, pinnedVersion, cancellationToken));
    }

    /// <summary>The recorded results, oldest first; the id breaks ties so the flakiness figure cannot move between requests.</summary>
    private async Task<IReadOnlyList<Row>> RowsAsync(
        Guid projectId, Guid caseId, IReadOnlyDictionary<Guid, CaseStatusView> byId, CancellationToken cancellationToken)
    {
        var found = await db.Set<TestExecutionRow>().AsNoTracking()
            .Where(execution => execution.ProjectId == projectId && execution.CaseId == caseId && execution.ExecutedAt != null)
            .Join(
                db.Set<TestRunRow>(),
                execution => execution.RunId,
                run => run.Id,
                (execution, run) => new { execution, run })
            .OrderBy(row => row.execution.ExecutedAt).ThenBy(row => row.execution.Id)
            .ToListAsync(cancellationToken);
        var pinned = await cases.PinnedCasesAsync(
            [.. found.Select(row => row.execution.CaseVersionId).Distinct()], cancellationToken);

        return
        [
            .. found.Select(row => new Row(
                row.execution,
                row.run,
                new CaseResult(
                    ExecutionViews.KindOf(row.execution.StatusId, byId),
                    // A pin that does not resolve is version 0: the result happened, and history is not shortened.
                    pinned.GetValueOrDefault(row.execution.CaseVersionId)?.VersionNo ?? 0,
                    row.run.ConfigurationId,
                    Instant.Of(row.execution.ExecutedAt.GetValueOrDefault()),
                    row.execution.ReleaseVersion ?? row.run.ReleaseVersion))),
        ];
    }

    /// <summary>The timeline, newest first: the reverse of the order the figures walked.</summary>
    private async Task<IReadOnlyList<ExecutionHistoryEntry>> EntriesAsync(
        Guid projectId,
        List<Row> rows,
        IReadOnlyDictionary<Guid, CaseStatusView> byId,
        CancellationToken cancellationToken)
    {
        if (rows.Count == 0)
        {
            return [];
        }

        var lookups = await LookupsAsync(projectId, rows, cancellationToken);
        return [.. Enumerable.Reverse(rows).Select(row => Entry(row, byId, lookups))];
    }

    /// <summary>One query each for everything a row names, whatever the length of the timeline.</summary>
    private async Task<Lookups> LookupsAsync(Guid projectId, List<Row> rows, CancellationToken cancellationToken)
    {
        Guid[] executionIds = [.. rows.Select(row => row.Execution.Id)];
        Guid[] userIds = [.. rows.Select(row => row.Execution.ExecutedBy).OfType<Guid>().Distinct()];
        Guid[] tokenIds = [.. rows.Select(row => row.Execution.ExecutedByToken).OfType<Guid>().Distinct()];
        Guid[] planIds = [.. rows.Select(row => row.Run.PlanId).OfType<Guid>().Distinct()];

        var resolved = await people.ResolveAsync(CompanyId, userIds, cancellationToken);
        // A credential's name, never its secret or id; one whose row has gone is nobody's.
        var tokenNames = await db.Set<ApiTokenRow>().AsNoTracking()
            .Where(token => tokenIds.Contains(token.Id))
            .ToDictionaryAsync(token => token.Id, token => token.Name, cancellationToken);
        var planKeys = await db.Set<TestPlanRow>().AsNoTracking()
            .Where(plan => planIds.Contains(plan.Id))
            .ToDictionaryAsync(plan => plan.Id, plan => plan.Key, cancellationToken);
        var environments = (await configurations.OfAsync(projectId, cancellationToken))
            .ToDictionary(found => found.Id, found => found.Name);
        var links = await db.Set<DefectLinkRow>().AsNoTracking()
            .Where(link => link.ExecutionId != null && executionIds.Contains(link.ExecutionId.Value))
            .OrderBy(link => link.ExternalKey).ThenBy(link => link.Id)
            .ToListAsync(cancellationToken);
        var evidence = await db.Set<EvidenceRow>()
            .Where(found => executionIds.Contains(found.ExecutionId))
            .GroupBy(found => found.ExecutionId)
            .Select(group => new { group.Key, Count = group.Count() })
            .ToDictionaryAsync(group => group.Key, group => group.Count, cancellationToken);

        return new Lookups(
            resolved,
            tokenNames,
            planKeys,
            environments,
            links.ToLookup(link => link.ExecutionId.GetValueOrDefault(), DefectLinkViews.Of),
            evidence);
    }

    private static ExecutionHistoryEntry Entry(Row row, IReadOnlyDictionary<Guid, CaseStatusView> byId, Lookups lookups)
    {
        var (execution, run, result) = row;
        var status = execution.StatusId is { } statusId ? byId.GetValueOrDefault(statusId) : null;
        return new ExecutionHistoryEntry(
            run.BuildNumber,
            result.CaseVersionNo,
            lookups.Configurations.GetValueOrDefault(run.ConfigurationId) ?? run.ConfigurationId.ToString("D"),
            [.. lookups.Defects[execution.Id]],
            execution.DurationMs is { } duration ? checked((int)duration) : null,
            lookups.Evidence.GetValueOrDefault(execution.Id),
            result.ExecutedAt,
            lookups.People[execution.ExecutedBy],
            execution.ExecutedByToken is { } token ? lookups.TokenNames.GetValueOrDefault(token) : null,
            execution.Id,
            run.PlanId is { } planId ? lookups.PlanKeys.GetValueOrDefault(planId) : null,
            result.ReleaseVersion,
            run.DeletedAt is not null,
            run.Id,
            run.Key,
            run.Name,
            ContractEnum.Parse<ExecutionHistoryEntrySource>(run.Source),
            status?.Color ?? UnrecordedColor,
            result.Kind,
            status?.Name ?? "Untested");
    }

    /// <summary>
    /// The case's versions, narrowed to the one in scope when one is: its own marker is where that scope begins.
    /// </summary>
    private async Task<IReadOnlyList<VersionMarker>> MarkersAsync(
        Guid caseId, int? pinnedVersion, CancellationToken cancellationToken)
    {
        var marks = await cases.VersionMarkersAsync(caseId, cancellationToken);
        return await VersionMarkerViews.OfAsync(
            people,
            CompanyId,
            [.. marks.Where(mark => pinnedVersion is null || mark.VersionNo == pinnedVersion)],
            cancellationToken);
    }

    private sealed record Row(TestExecutionRow Execution, TestRunRow Run, CaseResult Result);

    private sealed record Lookups(
        ExecutionPeople.PeopleIndex People,
        IReadOnlyDictionary<Guid, string> TokenNames,
        IReadOnlyDictionary<Guid, string> PlanKeys,
        IReadOnlyDictionary<Guid, string> Configurations,
        ILookup<Guid, DefectLinkView> Defects,
        IReadOnlyDictionary<Guid, int> Evidence);
}

using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Repository.Suites;

namespace Tcms.Repository.Cases;

/// <summary>
/// A search across the projects the caller can read — the Java <c>CrossProjectSearchService</c>. The request's project ids are
/// intersected with what the caller may read, never trusted: an id they hold no grant on is not an error and not a leak, it
/// simply matches nothing. The project predicate in <see cref="CaseSpecifications"/> is the whole boundary here, since every
/// project of the company is visible to the session's row-level security.
/// </summary>
internal sealed class CrossProjectSearchService(ProjectScope scope, CaseSearch search)
{
    public async Task<CaseSearchPage> SearchAsync(Guid userId, CrossProjectSearchQuery request, CancellationToken cancellationToken)
    {
        using var span = RepositoryTelemetry.Source.StartActivity(RepositoryTelemetry.CaseSearchSpan);
        span?.SetTag(RepositoryTelemetry.SearchScope, "company");
        span?.SetTag(TelemetryAttributes.UserId, userId);
        var visible = await scope.VisibleProjectsAsync(userId, cancellationToken);
        var gated = request.ProjectIds.Count == 0
            ? visible
            : [.. visible.Where(project => request.ProjectIds.Contains(project.Id))];
        span?.SetTag(RepositoryTelemetry.ProjectsSearched, gated.Count);
        if (gated.Count == 0)
        {
            return new CaseSearchPage([], request.Page, request.Size, 0);
        }

        var caseScope = CaseScope.AcrossProjects([.. gated.Select(project => project.Id)]);
        var query = request.AsCaseQuery();
        var byId = gated.ToDictionary(project => project.Id);
        var rows = await search.PageAsync(query, caseScope, cancellationToken);
        var total = await search.TotalAsync(query, caseScope, cancellationToken);
        span?.SetTag(RepositoryTelemetry.Matched, total);

        return new CaseSearchPage(
            [.. rows.Select(row =>
            {
                var project = byId[row.ProjectId];
                return new CaseSearchHit(
                    ContractEnumOf<AutomationStatus>(row.AutomationStatus),
                    row.Id,
                    row.Key,
                    checked((int)row.KeySeq),
                    ContractEnumOf<LifecycleStatus>(row.LifecycleStatus),
                    ContractEnumOf<Priority>(row.Priority),
                    project.Id,
                    project.Key,
                    project.Name,
                    row.Title,
                    Wire.Instant(row.UpdatedAt));
            })],
            request.Page,
            request.Size,
            total);
    }

    private static TEnum ContractEnumOf<TEnum>(string wire)
        where TEnum : struct, Enum => Tcms.Http.ContractEnum.Parse<TEnum>(wire);
}

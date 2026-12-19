using Microsoft.AspNetCore.Mvc;
using Tcms.Http.Contract;

namespace Tcms.Repository.Cases;

/// <summary>The query parameters of <c>GET /cases/search</c>, bound by name; repeated parameters are lists.</summary>
internal sealed record CaseSearchParameters(
    string? Q,
    [property: FromQuery(Name = "projectId")] Guid[]? ProjectIds,
    Guid? OwnerId,
    [property: FromQuery(Name = "tag")] string[]? Tags,
    LifecycleStatus[]? LifecycleStatus,
    AutomationStatus[]? AutomationStatus,
    Priority[]? Priority,
    int? Page,
    int? Size,
    string? Sort)
{
    public CrossProjectSearchQuery ToQuery() =>
        new(Q, ProjectIds, OwnerId, Tags, LifecycleStatus, AutomationStatus, Priority, Page ?? 0, Size ?? CaseQuery.DefaultSize, Sort);
}

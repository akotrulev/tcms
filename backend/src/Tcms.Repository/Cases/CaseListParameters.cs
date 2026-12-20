using Microsoft.AspNetCore.Mvc;
using Tcms.Http.Contract;

namespace Tcms.Repository.Cases;

/// <summary>
/// Every query parameter <c>GET /projects/{projectId}/cases</c> defines, bound by name. A repeated parameter is a list
/// (<c>?id=…&amp;id=…</c>, <c>?tag=a&amp;tag=b</c>). A value an enum cannot parse is a 400 rather than a dropped filter: a dropped
/// filter returns the project's entire case list under a heading that claims it is narrowed.
/// </summary>
internal sealed record CaseListParameters(
    Guid ProjectId,
    string? Q,
    [property: FromQuery(Name = "id")] Guid[]? Ids,
    Guid? SuiteId,
    Guid? FeatureId,
    Guid? TestTypeId,
    Guid? TestLevelId,
    Guid? OwnerId,
    LifecycleStatus[]? LifecycleStatus,
    AutomationStatus[]? AutomationStatus,
    Priority[]? Priority,
    HealthSignal[]? HealthSignal,
    [property: FromQuery(Name = "tag")] string[]? Tags,
    bool? Unfiled,
    string? ReleaseVersion,
    int? Page,
    int? Size,
    string? Sort)
{
    public CaseQuery ToQuery() =>
        new(
            Q, Ids, SuiteId, FeatureId, TestTypeId, TestLevelId, OwnerId, LifecycleStatus, AutomationStatus, Priority, HealthSignal, Tags,
            Unfiled ?? false, ReleaseVersion, Page ?? 0, Size ?? CaseQuery.DefaultSize, Sort);
}

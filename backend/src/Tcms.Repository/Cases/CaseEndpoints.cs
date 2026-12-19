using Microsoft.AspNetCore.Routing;

namespace Tcms.Repository.Cases;

/// <summary>
/// <c>CaseController</c>'s operations, a <c>static partial class</c> with one file per owning task (plan 027 D7): the reads are
/// <c>CaseEndpoints.Read.cs</c> (B3); each later part adds its own <c>Map…</c> and one call here. Every project-scoped route
/// answers a bodiless 404 for a project the caller cannot see, never a 403, since a 403 would confirm the id names something real.
/// </summary>
public static partial class CaseEndpoints
{
    internal const string Cases = "/projects/{projectId:guid}/cases";

    public static RouteGroupBuilder MapCaseEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        MapReads(api);
        MapWrites(api);
        MapLifecycle(api);
        MapBulk(api);
        MapGherkin(api);
        return api;
    }
}

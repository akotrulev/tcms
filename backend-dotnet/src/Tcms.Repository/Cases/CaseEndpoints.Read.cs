using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;

namespace Tcms.Repository.Cases;

public static partial class CaseEndpoints
{
    private static void MapReads(RouteGroupBuilder api)
    {
        api.MapGet(Cases, ListAsync);
        api.MapGet(Cases + "/{caseId:guid}", DetailAsync);
        api.MapGet(Cases + "/{caseId:guid}/versions", VersionsAsync);
    }

    /// <summary>
    /// A page of matching cases beside their facet counts. An empty <c>items</c> is a valid 200: the state of a freshly
    /// provisioned project, and of any filter combination narrowed past its data.
    /// </summary>
    internal static async Task<IResult> ListAsync(
        [AsParameters] CaseListParameters parameters, HttpContext http, CaseService cases, CancellationToken cancellationToken) =>
        await cases.SearchAsync(http.User.UserId(), parameters.ProjectId, parameters.ToQuery(), cancellationToken) is { } page
            ? Results.Ok(page)
            : Results.NotFound();

    internal static async Task<IResult> DetailAsync(
        Guid projectId, Guid caseId, HttpContext http, CaseDetailService detail, CancellationToken cancellationToken) =>
        await detail.FindOneAsync(http.User.UserId(), projectId, caseId, cancellationToken) is { } found
            ? Results.Ok(found)
            : Results.NotFound();

    /// <summary><c>200 []</c> for a case with no history is not a 404: every case authored before the edit endpoint existed has none.</summary>
    internal static async Task<IResult> VersionsAsync(
        Guid projectId, Guid caseId, HttpContext http, CaseVersionService versions, CancellationToken cancellationToken) =>
        await versions.FindForCaseAsync(http.User.UserId(), projectId, caseId, cancellationToken) is { } history
            ? Results.Ok(history)
            : Results.NotFound();
}

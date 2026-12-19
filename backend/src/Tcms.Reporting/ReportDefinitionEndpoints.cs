using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;

namespace Tcms.Reporting;

/// <summary>
/// <c>/projects/{projectId}/reports</c>, the saved definitions — the Java <c>ReportDefinitionController</c>. The list is the
/// caller's own, so two people reading one project's saved reports receive different lists.
/// </summary>
public static class ReportDefinitionEndpoints
{
    private const string Definitions = "/projects/{projectId:guid}/reports";

    public static RouteGroupBuilder MapReportDefinitionEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet(Definitions, ListAsync);
        api.MapPost(Definitions, CreateAsync);
        api.MapDelete(Definitions + "/{definitionId:guid}", DeleteAsync);
        return api;
    }

    internal static async Task<IResult> ListAsync(
        Guid projectId, HttpContext http, ReportDefinitionService definitions, CancellationToken cancellationToken) =>
        Answer(await definitions.ListAsync(http.User.UserId(), projectId, cancellationToken));

    internal static async Task<IResult> CreateAsync(
        Guid projectId,
        ReportDefinitionBody body,
        HttpContext http,
        ReportDefinitionService definitions,
        CancellationToken cancellationToken) =>
        Answer(await definitions.CreateAsync(http.User.UserId(), projectId, body, cancellationToken));

    internal static async Task<IResult> DeleteAsync(
        Guid projectId,
        Guid definitionId,
        HttpContext http,
        ReportDefinitionService definitions,
        CancellationToken cancellationToken) =>
        Answer(await definitions.DeleteAsync(http.User.UserId(), projectId, definitionId, cancellationToken));

    internal static IResult Answer(DefinitionOutcome outcome) => outcome switch
    {
        DefinitionOutcome.Listed listed => Results.Ok(listed.Views),
        DefinitionOutcome.Saved saved => Results.Json(saved.View, statusCode: StatusCodes.Status201Created),
        DefinitionOutcome.Deleted => Results.NoContent(),
        DefinitionOutcome.Invalid invalid => ProblemResults.BadRequest(invalid.Errors),
        DefinitionOutcome.Forbidden => ProblemResults.Forbidden(ReportPermissions.MayNotView),
        _ => Results.NotFound(),
    };
}

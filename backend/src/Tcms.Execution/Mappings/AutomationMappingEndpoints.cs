using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;

namespace Tcms.Execution.Mappings;

/// <summary>A project's learned test-name bindings — the Java <c>AutomationMappingController</c>.</summary>
public static class AutomationMappingEndpoints
{
    private const string Mappings = "/projects/{projectId:guid}/automation-mappings";

    public static RouteGroupBuilder MapAutomationMappingEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet(Mappings, ListAsync);
        api.MapPost(Mappings, ConfirmAsync);
        api.MapDelete(Mappings + "/{mappingId:guid}", DeleteAsync);
        return api;
    }

    internal static async Task<IResult> ListAsync(
        Guid projectId, HttpContext http, AutomationMappingService mappings, CancellationToken cancellationToken) =>
        Respond(await mappings.ListAsync(http.User.UserId(), projectId, cancellationToken));

    internal static async Task<IResult> ConfirmAsync(
        Guid projectId,
        AutomationMappingBody? body,
        HttpContext http,
        AutomationMappingService mappings,
        CancellationToken cancellationToken) =>
        // No body is both fields missing, answered as field errors.
        Respond(await mappings.ConfirmAsync(
            http.User.UserId(), projectId, body ?? new AutomationMappingBody(null, null), cancellationToken));

    internal static async Task<IResult> DeleteAsync(
        Guid projectId, Guid mappingId, HttpContext http, AutomationMappingService mappings, CancellationToken cancellationToken) =>
        Respond(await mappings.DeleteAsync(http.User.UserId(), projectId, mappingId, cancellationToken));

    /// <summary>One mapping for the three operations, so they agree on what each outcome means.</summary>
    internal static IResult Respond(AutomationMappingWrite outcome) => outcome switch
    {
        AutomationMappingWrite.Listed listed => Results.Ok(listed.Views),
        AutomationMappingWrite.Confirmed confirmed => Results.Ok(confirmed.View),
        AutomationMappingWrite.Deleted => Results.NoContent(),
        AutomationMappingWrite.NotFound => Results.NotFound(),
        AutomationMappingWrite.Forbidden => ProblemResults.Forbidden("You do not have permission to edit this project's cases."),
        AutomationMappingWrite.Invalid invalid => ProblemResults.DetailsNeedCorrecting(invalid.Errors),
        _ => throw new InvalidOperationException($"Unmapped mapping outcome {outcome.GetType().Name}."),
    };
}

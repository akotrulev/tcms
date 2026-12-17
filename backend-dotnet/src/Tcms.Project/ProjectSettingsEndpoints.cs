using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Project;

/// <summary>
/// <c>/projects/{projectId}/settings</c> and its review-impact read — the Java <c>ProjectSettingsController</c>. Reading the
/// settings costs project visibility only; the write and the impact read cost <c>project:settings</c>.
/// </summary>
public static class ProjectSettingsEndpoints
{
    private const string Settings = "/projects/{projectId:guid}/settings";
    private const string Forbidden = "You do not have permission to change this project's settings.";

    public static RouteGroupBuilder MapProjectSettingsEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet(Settings, GetAsync);
        api.MapPut(Settings, PutAsync);
        api.MapGet(Settings + "/review-impact", ReviewImpactAsync);
        return api;
    }

    internal static async Task<IResult> GetAsync(
        Guid projectId, HttpContext http, ProjectSettingsService settings, CancellationToken cancellationToken) =>
        await settings.FindAsync(http.User.UserId(), projectId, cancellationToken) is { } view
            ? Results.Ok(view)
            : Results.NotFound();

    internal static async Task<IResult> PutAsync(
        Guid projectId, ProjectSettingsBody? body, HttpContext http, ProjectSettingsService settings,
        CancellationToken cancellationToken) =>
        await settings.UpdateAsync(http.User.UserId(), projectId, body, cancellationToken) switch
        {
            SettingsWrite.Updated updated => Results.Ok(updated.View),
            SettingsWrite.Invalid invalid => ProblemResults.BadRequest(invalid.Errors),
            SettingsWrite.Forbidden => ProblemResults.Forbidden(Forbidden, "project:settings", ProblemScope.PROJECT),
            _ => Results.NotFound(),
        };

    internal static async Task<IResult> ReviewImpactAsync(
        Guid projectId, HttpContext http, ProjectSettingsService settings, CancellationToken cancellationToken) =>
        await settings.ReviewImpactAsync(http.User.UserId(), projectId, cancellationToken) switch
        {
            ProjectSettingsService.ImpactRead.Allowed allowed => Results.Ok(allowed.View),
            ProjectSettingsService.ImpactRead.Denied => ProblemResults.Forbidden(Forbidden, "project:settings", ProblemScope.PROJECT),
            _ => Results.NotFound(),
        };
}

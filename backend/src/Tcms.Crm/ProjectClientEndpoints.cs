using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Identity;
using Tcms.Tenancy;

namespace Tcms.Crm;

/// <summary>
/// The picker and <c>PUT /projects/{projectId}/client</c> — the Java <c>ProjectClientController</c>. Here rather than in
/// <c>Tcms.Project</c> because both need a client row, which only this module can see.
/// </summary>
public static class ProjectClientEndpoints
{
    private const string Forbidden = "You do not have permission to change this project's settings.";

    public static RouteGroupBuilder MapProjectClientEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        var module = api.MapGroup(string.Empty).RequireModule(CompanyModule.Clients);
        module.MapGet("/projects/{projectId:guid}/settings/client-options", OptionsAsync);
        module.MapPut("/projects/{projectId:guid}/client", AttachAsync);
        return api;
    }

    internal static async Task<IResult> OptionsAsync(
        Guid projectId, HttpContext http, ProjectClientService clients, CancellationToken cancellationToken) =>
        CrmResults.Answer(await clients.PickableAsync(http.User.UserId(), projectId, cancellationToken), Forbidden);

    internal static async Task<IResult> AttachAsync(
        Guid projectId, ProjectClientInput body, HttpContext http, ProjectClientService clients, CancellationToken cancellationToken) =>
        CrmResults.Answer(await clients.AttachAsync(http.User.UserId(), projectId, body.ClientId, cancellationToken), Forbidden);
}

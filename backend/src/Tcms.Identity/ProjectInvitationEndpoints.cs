using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Identity;

/// <summary>
/// <c>POST /projects/{projectId}/invitations</c> (plan 034), behind <c>project:members</c> on the project, asked before the
/// payload is judged: a refused caller must not learn whether an address is a member here.
/// </summary>
public static class ProjectInvitationEndpoints
{
    public static RouteGroupBuilder MapProjectInvitationEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapPost("/projects/{projectId:guid}/invitations", InviteAsync)
            .RequirePermission(AdminDirectory.ManageProjectMembers);
        return api;
    }

    internal static async Task<IResult> InviteAsync(
        Guid projectId, ProjectInvitationInput body, HttpContext http, ProjectInviteService invites,
        CancellationToken cancellationToken) =>
        Render(await invites.InviteAsync(http.User.UserId(), projectId, body, cancellationToken));

    /// <summary>201 only when a fresh link was minted, as <c>POST /users</c> answers.</summary>
    internal static IResult Render(ProjectInvite outcome) => outcome switch
    {
        ProjectInvite.Invited invited => Results.Json(invited.View, statusCode: StatusCodes.Status201Created),
        ProjectInvite.Unchanged unchanged => Results.Ok(unchanged.View),
        ProjectInvite.Invalid invalid => ProblemResults.BadRequest(invalid.Errors),
        _ => throw new InvalidOperationException($"Unmapped invitation outcome {outcome.GetType().Name}."),
    };
}

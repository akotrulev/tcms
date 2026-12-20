using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Identity;

/// <summary>
/// The company's administration surface — its people, the role catalogue and the grants — the Java
/// <c>AdminController</c> (<c>/teams</c> is plan 026 B6's). One contract tag, several gates, every verdict computed in the
/// services and only rendered here. The caller is the session's subject and the company the session's; neither is a
/// parameter.
/// </summary>
public static class AdminEndpoints
{
    private const string ManageAccess = "You do not have permission to manage access here.";

    public static RouteGroupBuilder MapAdminEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet("/users", ListUsersAsync);
        api.MapPost("/users", InviteAsync);
        api.MapDelete("/users/{userId:guid}", RemoveAsync);
        api.MapGet("/roles", ListRolesAsync);
        api.MapGet("/role-assignments", ListRoleAssignmentsAsync);
        api.MapPost("/role-assignments", GrantAsync);
        api.MapPatch("/role-assignments/{assignmentId:guid}", ChangeAsync);
        api.MapDelete("/role-assignments/{assignmentId:guid}", RevokeAsync);
        return api;
    }

    internal static async Task<IResult> ListUsersAsync(HttpContext http, AdminDirectory directory, CancellationToken cancellationToken) =>
        Results.Ok(await directory.ListUsersAsync(http.User.UserId(), cancellationToken));

    /// <summary>201 only when a fresh link was minted — the one answer after which a message is on its way; no Location.</summary>
    internal static async Task<IResult> InviteAsync(
        UserInvitationInput body, HttpContext http, MembershipInviteService invites, CancellationToken cancellationToken) =>
        await invites.InviteAsync(http.User.UserId(), body, cancellationToken) switch
        {
            MembershipInvite.Invited invited => Results.Json(invited.View, statusCode: StatusCodes.Status201Created),
            MembershipInvite.Unchanged unchanged => Results.Ok(unchanged.View),
            MembershipInvite.Invalid invalid => ProblemResults.BadRequest(invalid.Errors),
            MembershipInvite.Forbidden => MembersForbidden(),
            var outcome => throw new InvalidOperationException($"Unmapped invite outcome {outcome.GetType().Name}."),
        };

    /// <summary>204 whether they were a member or not; removing yourself is a field error on <c>userId</c>.</summary>
    internal static async Task<IResult> RemoveAsync(
        Guid userId, HttpContext http, MembershipRemovalService removals, CancellationToken cancellationToken) =>
        await removals.RemoveAsync(http.User.UserId(), userId, cancellationToken) switch
        {
            MembershipRemoval.Removed => Results.NoContent(),
            MembershipRemoval.SelfRemoval => ProblemResults.BadRequest(new Dictionary<string, IReadOnlyList<string>>
            {
                ["userId"] = ["You cannot remove yourself from this company. Ask another administrator to do it."],
            }),
            MembershipRemoval.Forbidden => MembersForbidden(),
            var outcome => throw new InvalidOperationException($"Unmapped removal outcome {outcome}."),
        };

    internal static async Task<IResult> ListRolesAsync(HttpContext http, AdminDirectory directory, CancellationToken cancellationToken) =>
        Results.Ok(await directory.ListRolesAsync(http.User.UserId(), cancellationToken));

    /// <summary>A <paramref name="projectId"/> the caller cannot administer answers <c>[]</c>, not 404.</summary>
    internal static async Task<IResult> ListRoleAssignmentsAsync(
        Guid? projectId, HttpContext http, AdminDirectory directory, CancellationToken cancellationToken) =>
        Results.Ok(await directory.ListRoleAssignmentsAsync(http.User.UserId(), projectId, cancellationToken));

    /// <summary>201 with the grant's own Location for a new grant, 200 for one that already existed.</summary>
    internal static async Task<IResult> GrantAsync(
        RoleAssignmentInput body, HttpContext http, RoleGrantService grants, CancellationToken cancellationToken) =>
        await grants.GrantAsync(http.User.UserId(), body, cancellationToken) switch
        {
            RoleGrant.Created created => Results.Created($"/api/v1/role-assignments/{created.View.Id}", created.View),
            RoleGrant.Existing existing => Results.Ok(existing.View),
            RoleGrant.Invalid invalid => ProblemResults.BadRequest(invalid.Errors),
            RoleGrant.AlreadyOnProject held => ProblemResults.AlreadyOnProject(held.RoleName),
            RoleGrant.Forbidden => GrantForbidden(),
            RoleGrant.NotFound => Results.NotFound(),
            var outcome => throw new InvalidOperationException($"Unmapped grant outcome {outcome.GetType().Name}."),
        };

    internal static async Task<IResult> ChangeAsync(
        Guid assignmentId, RoleAssignmentChange body, HttpContext http, RoleGrantService grants,
        CancellationToken cancellationToken) =>
        Render(await grants.ChangeAsync(http.User.UserId(), assignmentId, body.RoleId, cancellationToken));

    internal static async Task<IResult> RevokeAsync(
        Guid assignmentId, HttpContext http, RoleGrantService grants, CancellationToken cancellationToken) =>
        Render(await grants.RevokeAsync(http.User.UserId(), assignmentId, cancellationToken));

    internal static IResult Render(RoleChange outcome) => outcome switch
    {
        RoleChange.Changed changed => Results.Ok(changed.View),
        RoleChange.Invalid invalid => ProblemResults.BadRequest(invalid.Errors),
        RoleChange.LastManager last => ProblemResults.LastManager(last.Name),
        RoleChange.Forbidden => GrantForbidden(),
        RoleChange.NotFound => Results.NotFound(),
        _ => throw new InvalidOperationException($"Unmapped change outcome {outcome.GetType().Name}."),
    };

    internal static IResult Render(RoleRevocation outcome) => outcome switch
    {
        RoleRevocation.Revoked => Results.NoContent(),
        RoleRevocation.SelfLockout => ProblemResults.BadRequest(new Dictionary<string, IReadOnlyList<string>>
        {
            ["assignmentId"] =
            [
                "This grant is what lets you manage access here, so removing it would lock you out. Ask another "
                + "administrator to remove it.",
            ],
        }),
        RoleRevocation.LastManager last => ProblemResults.LastManager(last.Name),
        RoleRevocation.Forbidden => GrantForbidden(),
        RoleRevocation.NotFound => Results.NotFound(),
        _ => throw new InvalidOperationException($"Unmapped revoke outcome {outcome.GetType().Name}."),
    };

    private static ProblemResult MembersForbidden() =>
        ProblemResults.Forbidden(ManageAccess, AdminDirectory.ManageCompanyMembers, ProblemScope.COMPANY);

    /// <summary>No key: which of <c>project:members</c> and <c>company:members</c> was missing depends on the grant's scope.</summary>
    private static ProblemResult GrantForbidden() => ProblemResults.Forbidden(ManageAccess);
}

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Identity;

/// <summary>
/// <c>/teams</c> and its five writes — the Java <c>TeamController</c>. The read is <see cref="AdminDirectory"/>'s, gated on
/// <c>company:read</c> like the rest of the directory; the writes are <see cref="TeamWriteService"/>'s, gated on
/// <c>company:teams</c>. The caller is the session's subject, never a parameter.
/// </summary>
public static class TeamEndpoints
{
    public static RouteGroupBuilder MapTeamEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet("/teams", ListAsync);
        api.MapPost("/teams", CreateAsync);
        api.MapPut("/teams/{teamId:guid}", UpdateAsync);
        api.MapDelete("/teams/{teamId:guid}", DeleteAsync);
        api.MapPut("/teams/{teamId:guid}/members/{userId:guid}", PutMemberAsync);
        api.MapDelete("/teams/{teamId:guid}/members/{userId:guid}", RemoveMemberAsync);
        return api;
    }

    internal static async Task<IResult> ListAsync(HttpContext http, AdminDirectory directory, CancellationToken cancellationToken) =>
        Results.Ok(await directory.ListTeamsAsync(http.User.UserId(), cancellationToken));

    internal static async Task<IResult> CreateAsync(
        TeamInput body, HttpContext http, TeamWriteService writes, CancellationToken cancellationToken) =>
        await writes.CreateAsync(http.User.UserId(), body, cancellationToken) switch
        {
            TeamWrite.Created created => Results.Created($"/api/v1/teams/{created.View.Id:D}", created.View),
            var outcome => Render(outcome),
        };

    internal static async Task<IResult> UpdateAsync(
        Guid teamId, TeamInput body, HttpContext http, TeamWriteService writes, CancellationToken cancellationToken) =>
        Render(await writes.UpdateAsync(http.User.UserId(), teamId, body, cancellationToken));

    internal static async Task<IResult> DeleteAsync(
        Guid teamId, HttpContext http, TeamWriteService writes, CancellationToken cancellationToken) =>
        Render(await writes.DeleteAsync(http.User.UserId(), teamId, cancellationToken));

    internal static async Task<IResult> PutMemberAsync(
        Guid teamId, Guid userId, TeamMemberBody body, HttpContext http, TeamWriteService writes, CancellationToken cancellationToken) =>
        Render(await writes.PutMemberAsync(http.User.UserId(), teamId, userId, body?.Lead, cancellationToken));

    internal static async Task<IResult> RemoveMemberAsync(
        Guid teamId, Guid userId, HttpContext http, TeamWriteService writes, CancellationToken cancellationToken) =>
        Render(await writes.RemoveMemberAsync(http.User.UserId(), teamId, userId, cancellationToken));

    internal static IResult Render(TeamWrite outcome) => outcome switch
    {
        TeamWrite.Created created => Results.Ok(created.View),
        TeamWrite.Updated updated => Results.Ok(updated.View),
        TeamWrite.Deleted => Results.NoContent(),
        TeamWrite.NotFound => Results.NotFound(),
        TeamWrite.Forbidden => ProblemResults.Forbidden(
            "You do not have permission to manage this company's teams.", "company:teams", ProblemScope.COMPANY),
        TeamWrite.Invalid invalid => ProblemResults.DetailsNeedCorrecting(invalid.Errors),
        TeamWrite.StillInUse inUse => StillInUse(inUse),
        _ => throw new InvalidOperationException($"Unmapped team outcome {outcome.GetType().Name}."),
    };

    internal static ProblemResult StillInUse(TeamWrite.StillInUse inUse)
    {
        ArgumentNullException.ThrowIfNull(inUse);
        var errors = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        if (inUse.Grants > 0)
        {
            errors["grants"] =
            [
                inUse.Grants == 1
                    ? "1 role grant is made through this team. Revoke it first — deleting the team would revoke it silently."
                    : $"{inUse.Grants} role grants are made through this team. Revoke them first — deleting the team would revoke "
                      + "them silently.",
            ];
        }

        if (inUse.Children > 0)
        {
            errors["children"] =
            [
                inUse.Children == 1
                    ? "1 team sits below this one. Move or delete it first."
                    : $"{inUse.Children} teams sit below this one. Move or delete them first.",
            ];
        }

        return ProblemResults.Conflict("Team is still in use", "Clear what still points at this team before deleting it.", errors);
    }
}

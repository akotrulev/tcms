using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Identity;

namespace Tcms.Auth;

/// <summary>
/// Redeeming an invitation — the Java <c>InvitationController</c>, the only two operations reachable with no account at
/// all, so under the public <c>/auth/**</c>. An unknown, expired, spent, revoked or deactivated token is one bodiless 404
/// with no reason; the service collapsed them and this does not un-collapse them.
/// </summary>
public static class InvitationEndpoints
{
    public static RouteGroupBuilder MapInvitationEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet("/auth/invitations/{token}", PreviewAsync);
        api.MapPost("/auth/invitations/{token}/accept", AcceptAsync);
        return api;
    }

    internal static async Task<IResult> PreviewAsync(string token, IInvitationService invitations, CancellationToken cancellationToken) =>
        await invitations.PreviewAsync(token, cancellationToken) is { } preview
            ? Results.Ok(new InvitationPreview(preview.DisplayName, preview.Email, preview.PasswordRequired))
            : Results.NotFound();

    /// <summary>
    /// 204, not a session: the invitee signs in afterwards with the password just chosen. A refused password is a 422 that
    /// says why — it describes what the caller typed, not the account.
    /// </summary>
    internal static async Task<IResult> AcceptAsync(
        string token, InvitationAcceptBody body, IInvitationService invitations, CancellationToken cancellationToken) =>
        await invitations.AcceptAsync(token, body?.Password, cancellationToken) switch
        {
            InvitationAcceptance.Accepted => Results.NoContent(),
            InvitationAcceptance.Refused { Reason: InvitationRefusal.NotRedeemable } => Results.NotFound(),
            InvitationAcceptance.Refused refused =>
                ProblemResults.Unprocessable("The password was not accepted", refused.Detail ?? string.Empty),
            var outcome => throw new InvalidOperationException($"Unmapped acceptance {outcome.GetType().Name}."),
        };
}

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Identity;

/// <summary>
/// <c>/projects/{projectId}/ci-credentials</c> (plan 034), each operation behind <c>project:members</c> on the project: a
/// project the caller cannot read is a 404, one they read and do not staff a 403, before the body is judged.
/// </summary>
public static class ProjectCiCredentialEndpoints
{
    private const string Credentials = "/projects/{projectId:guid}/ci-credentials";

    public static RouteGroupBuilder MapProjectCiCredentialEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet(Credentials, ListAsync).RequirePermission(AdminDirectory.ManageProjectMembers);
        api.MapPost(Credentials, CreateAsync).RequirePermission(AdminDirectory.ManageProjectMembers);
        api.MapDelete(Credentials + "/{tokenId:guid}", RevokeAsync).RequirePermission(AdminDirectory.ManageProjectMembers);
        return api;
    }

    internal static async Task<IResult> ListAsync(
        Guid projectId, ProjectCiCredentialService credentials, CancellationToken cancellationToken) =>
        Results.Ok(await credentials.ListAsync(projectId, cancellationToken));

    internal static async Task<IResult> CreateAsync(
        Guid projectId, CiCredentialInput body, HttpContext http, ProjectCiCredentialService credentials,
        CancellationToken cancellationToken) =>
        Render(await credentials.CreateAsync(http.User.UserId(), projectId, body, cancellationToken));

    internal static async Task<IResult> RevokeAsync(
        Guid projectId, Guid tokenId, HttpContext http, ProjectCiCredentialService credentials,
        CancellationToken cancellationToken) =>
        Render(await credentials.RevokeAsync(http.User.UserId(), projectId, tokenId, cancellationToken));

    /// <summary>A 201 with no Location: a credential has no URL to read it back from, and its secret is in this body only.</summary>
    internal static IResult Render(ApiTokenOutcome outcome) => outcome switch
    {
        ApiTokenOutcome.Issued issued => Results.Created((string?)null, IssuedViewOf(issued.View)),
        ApiTokenOutcome.Revoked => Results.NoContent(),
        ApiTokenOutcome.NotFound => Results.NotFound(),
        ApiTokenOutcome.Invalid invalid => ProblemResults.DetailsNeedCorrecting(invalid.Errors),
        _ => throw new InvalidOperationException($"Unmapped CI credential outcome {outcome.GetType().Name}."),
    };

    private static IssuedCiCredential IssuedViewOf(IssuedApiToken issued)
    {
        var view = ProjectCiCredentialService.ViewOf(issued.Token);
        return new IssuedCiCredential(
            view.CreatedAt, view.ExpiresAt, view.Id, view.LastUsedAt, view.Name, view.OwnerId, view.ProjectId,
            view.RevokedAt, view.RoleId, view.RoleName, issued.Secret, view.TokenPrefix);
    }
}

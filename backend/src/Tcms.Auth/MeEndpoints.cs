using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Identity;
using Tcms.Tenancy;

namespace Tcms.Auth;

/// <summary>
/// Who the caller is and what they may do, and the two self-service acts on their account — the Java <c>MeController</c>.
/// The caller is read from the authenticated principal and the company from the request's scope, never from a parameter:
/// a <c>userId</c> query on <c>/me/permissions</c> would answer what <em>another</em> user may do.
/// </summary>
public static class MeEndpoints
{
    private const int MaxCurrentPassword = 400;

    public static RouteGroupBuilder MapMeEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet("/me", MeAsync);
        api.MapGet("/me/permissions", PermissionsAsync);
        api.MapPost("/me/password", ChangePasswordAsync).RequireSession();
        api.MapPost("/me/sign-out-others", SignOutOthersAsync).RequireSession();
        return api;
    }

    internal static async Task<IResult> MeAsync(
        HttpContext http, ICompanyContext company, CurrentUserService currentUser, CancellationToken cancellationToken) =>
        Results.Ok(await currentUser.DescribeAsync(http.User.UserId(), company.CompanyId, cancellationToken));

    /// <summary>
    /// Effective permissions, for hiding affordances — three different questions (plan §6b): with a project, the SYSTEM,
    /// COMPANY and PROJECT terms (an unreachable project and a missing one both answer empty, §6t); with a company and no
    /// project, SYSTEM and COMPANY only — not "on some project"; with no company, SYSTEM only. Sorted by key, so two answers
    /// diff. <c>modules</c> is the open company's, with or without a project, and all off with no company open.
    /// </summary>
    internal static async Task<IResult> PermissionsAsync(
        Guid? projectId,
        HttpContext http,
        ICompanyContext company,
        IPermissionEvaluator permissions,
        ICompanyModules companyModules,
        CancellationToken cancellationToken)
    {
        var userId = http.User.UserId();
        var resolved = company.CompanyId is null
            ? await permissions.EvaluateInstanceWideAsync(userId, cancellationToken)
            : projectId is not { } project
                ? await permissions.EvaluateCompanyWideAsync(userId, cancellationToken)
                : await permissions.EvaluateAsync(userId, project, cancellationToken);
        var modules = await companyModules.ReadAsync(cancellationToken);
        return Results.Ok(new EffectivePermissions(
            new CompanyModules(modules.Billing, modules.Clients, modules.Staffing, modules.Time),
            [.. resolved.Qualifiers.OrderBy(held => held.Key, StringComparer.Ordinal)
                .Select(held => ContractPermissions.Of(held.Key, held.Value))],
            projectId));
    }

    /// <summary>
    /// Sets or changes the calling account's password. A POST, not a PUT: the second identical call is refused, its
    /// <c>currentPassword</c> having just stopped being current. A wrong current password is 400 on that field, not 401 —
    /// the session is fine, and a 401 would trip the SPA's session recovery for a typo.
    /// </summary>
    internal static async Task<IResult> ChangePasswordAsync(
        PasswordChangeBody body, HttpContext http, AccountSecurityService security, CancellationToken cancellationToken)
    {
        if (body.NewPassword is not { } newPassword)
        {
            return ProblemResults.BadRequest(Field("newPassword", "must not be null"));
        }

        if (body.CurrentPassword is { Length: > MaxCurrentPassword })
        {
            return ProblemResults.BadRequest(Field("currentPassword", $"size must be between 0 and {MaxCurrentPassword}"));
        }

        var change = await security.ChangePasswordAsync(http.User.UserId(), body.CurrentPassword, newPassword, cancellationToken);
        return change.Outcome switch
        {
            PasswordChangeOutcome.Changed => Results.NoContent(),
            PasswordChangeOutcome.WrongCurrent =>
                ProblemResults.BadRequest(Field("currentPassword", "That is not this account's current password.")),
            _ => ProblemResults.Unprocessable(
                "The password was not accepted", change.Rejection ?? string.Empty, Field("newPassword", change.Rejection ?? string.Empty)),
        };
    }

    /// <summary>
    /// Bumps the <c>pv</c> epoch and answers 200 with a fresh session: the caller's own token dies with the bump, and a 204
    /// would sign them out too, one request later. Every other device meets a 401 and its ordinary session recovery.
    /// </summary>
    internal static async Task<IResult> SignOutOthersAsync(
        HttpContext http,
        ICompanyContext company,
        AccountSecurityService security,
        CurrentUserService currentUser,
        CancellationToken cancellationToken)
    {
        var userId = http.User.UserId();
        var session = await security.SignOutOthersAsync(userId, company.CompanyId, cancellationToken);
        return Results.Ok(new AuthResult(
            session.ExpiresAt, session.Token, await currentUser.DescribeAsync(userId, company.CompanyId, cancellationToken)));
    }

    private static Dictionary<string, IReadOnlyList<string>> Field(string name, string message) =>
        new(StringComparer.Ordinal) { [name] = [message] };
}

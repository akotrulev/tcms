using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using PersistedRole = Tcms.Identity.Persistence.Role;
using TokenEntity = Tcms.Identity.Persistence.ApiToken;
using TokenView = Tcms.Http.Contract.ApiToken;

namespace Tcms.Identity;

/// <summary>
/// A project's CI credentials (plan 034): <c>Automation Service</c> tokens pinned to the project, owned by whoever made
/// them. The caller has passed <c>project:members</c> on the project before any of these run; a token of another project or
/// another role is <see cref="ApiTokenOutcome.NotFound"/>, as though it did not exist.
/// </summary>
internal sealed class ProjectCiCredentialService(TcmsDbContext db, ApiTokenService tokens, ICompanyContext companyContext)
{
    /// <summary>Newest first, revoked ones included.</summary>
    public async Task<IReadOnlyList<CiCredential>> ListAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var rows = await db.Set<TokenEntity>().AsNoTracking()
            .Where(row => row.ProjectId == projectId && row.RoleId == PersistedRole.AutomationServiceId)
            .OrderByDescending(row => row.CreatedAt)
            .ThenByDescending(row => row.Id)
            .ToListAsync(cancellationToken);
        var roleName = await db.Set<PersistedRole>()
            .Where(role => role.Id == PersistedRole.AutomationServiceId)
            .Select(role => role.Name)
            .SingleAsync(cancellationToken);
        var names = new Dictionary<Guid, string> { [PersistedRole.AutomationServiceId] = roleName };
        return rows.Select(row => ViewOf(ApiTokenService.ViewOf(row, names))).ToList();
    }

    /// <summary>The role, the project and the owner are never the body's: it names the credential and may date its end.</summary>
    public async Task<ApiTokenOutcome> CreateAsync(
        Guid callerId, Guid projectId, CiCredentialInput input, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        using var activity = StartWrite(callerId, projectId, "issue");
        var request = new ApiTokenRequest(input.Name, PersistedRole.AutomationServiceId, projectId, input.ExpiresAt);
        var outcome = await tokens.MintCiAsync(callerId, request, cancellationToken);
        Finish(activity, outcome);
        return outcome;
    }

    public async Task<ApiTokenOutcome> RevokeAsync(Guid callerId, Guid projectId, Guid tokenId, CancellationToken cancellationToken)
    {
        using var activity = StartWrite(callerId, projectId, "revoke");
        var found = await db.Set<TokenEntity>().SingleOrDefaultAsync(
            row => row.Id == tokenId && row.ProjectId == projectId && row.RoleId == PersistedRole.AutomationServiceId,
            cancellationToken);
        var outcome = found is null
            ? new ApiTokenOutcome.NotFound()
            : await tokens.WithdrawAsync(found, callerId, ApiTokenService.ProjectSurface, cancellationToken);
        Finish(activity, outcome);
        return outcome;
    }

    internal static CiCredential ViewOf(TokenView token) =>
        new(
            token.CreatedAt,
            token.ExpiresAt,
            token.Id,
            token.LastUsedAt,
            token.Name,
            token.OwnerId,
            token.ProjectId ?? throw new InvalidOperationException($"CI credential {token.Id} names no project."),
            token.RevokedAt,
            token.RoleId,
            token.RoleName,
            token.TokenPrefix);

    private Activity? StartWrite(Guid callerId, Guid projectId, string method)
    {
        var activity = IdentityTelemetry.Source.StartActivity(IdentityTelemetry.CiCredentialWriteSpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, companyContext.CompanyId);
        activity?.SetTag(TelemetryAttributes.UserId, callerId);
        activity?.SetTag(TelemetryAttributes.ProjectId, projectId);
        activity?.SetTag(TelemetryAttributes.Method, method);
        return activity;
    }

    private static void Finish(Activity? activity, ApiTokenOutcome outcome) =>
        activity?.SetTag(TelemetryAttributes.Outcome, outcome switch
        {
            ApiTokenOutcome.Issued => "issued",
            ApiTokenOutcome.Revoked => "revoked",
            ApiTokenOutcome.Invalid => "invalid",
            ApiTokenOutcome.NotFound => "not_found",
            _ => throw new UnreachableException($"A CI credential write answered {outcome.GetType().Name}."),
        });
}

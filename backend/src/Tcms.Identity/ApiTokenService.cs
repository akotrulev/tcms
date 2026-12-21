using System.Globalization;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Tcms.Http;
using Tcms.Identity.Persistence;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using AuditEventEntity = Tcms.Tenancy.Persistence.AuditEvent;
using IssuedApiTokenView = Tcms.Http.Contract.IssuedApiToken;
using PersistedRole = Tcms.Identity.Persistence.Role;
using PersistedRoleScope = Tcms.Identity.Persistence.RoleScope;
using ProjectEntity = Tcms.Project.Persistence.Project;
using TokenEntity = Tcms.Identity.Persistence.ApiToken;
using TokenView = Tcms.Http.Contract.ApiToken;

namespace Tcms.Identity;

/// <summary>
/// Issuing, listing and revoking API tokens — the Java <c>ApiTokenService</c>. The administrative surface is gated on
/// <c>token:issue</c> at COMPANY scope (<see cref="AdminReach.IssueTokens"/>), asked before the payload is judged; the
/// <c>Owned</c> paths are <see cref="AssistantService"/>'s and ask no permission; the project paths are
/// <see cref="ProjectCiCredentialService"/>'s, gated on <c>project:members</c>. The secret leaves exactly once, in the
/// issue answer: the row keeps its prefix, <c>api_token_lookup</c> its digest, and the audit row the prefix only.
/// </summary>
internal sealed partial class ApiTokenService(
    TcmsDbContext db,
    AdminDirectory directory,
    ICompanyContext companyContext,
    ITokenContext token,
    TimeProvider time,
    IIdGenerator ids,
    ILogger<ApiTokenService> logger) : IApiTokenService
{
    public const string AdminSurface = "admin";
    public const string AssistantSurface = "assistant";
    public const string ProjectSurface = "project";
    public const string ServerAgentSurface = "server_agent";

    private const int MaxName = 120;
    private const int MaxCiName = 100;
    private const string AuditIssued = "api_token.issued";
    private const string AuditRevoked = "api_token.revoked";
    private const string AuditTarget = "api_token";

    /// <summary>Every token of the company, newest first, revoked ones included: a revoked token is evidence.</summary>
    /// <returns><see cref="ApiTokenOutcome.Forbidden"/> rather than an empty list, which would claim the company has none.</returns>
    public async Task<ApiTokenOutcome> ListAsync(Guid callerId, CancellationToken cancellationToken)
    {
        if (!(await directory.ReachOfAsync(callerId, cancellationToken)).IssueTokens)
        {
            return new ApiTokenOutcome.Forbidden();
        }

        var roleNames = await RoleNamesAsync(cancellationToken);
        var tokens = await db.Set<TokenEntity>().AsNoTracking()
            .Where(row => row.Purpose == ApiTokenPurpose.Api)
            .OrderByDescending(row => row.CreatedAt)
            .ThenByDescending(row => row.Id)
            .ToListAsync(cancellationToken);
        return new ApiTokenOutcome.Listed(tokens.Select(row => ViewOf(row, roleNames)).ToList());
    }

    /// <summary>A project that is not this company's answers 404 before the gate: the status is not an oracle.</summary>
    public async Task<ApiTokenOutcome> IssueAsync(Guid callerId, ApiTokenRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.ProjectId is { } projectId && !await ProjectExistsAsync(projectId, cancellationToken))
        {
            return new ApiTokenOutcome.NotFound();
        }

        if (!(await directory.ReachOfAsync(callerId, cancellationToken)).IssueTokens)
        {
            return new ApiTokenOutcome.Forbidden();
        }

        return await MintAsync(callerId, request, MaxName, AdminSurface, cancellationToken);
    }

    /// <summary>A token the caller issues for themselves — <see cref="AssistantService"/>'s path, which asks no permission.</summary>
    public async Task<ApiTokenOutcome> MintOwnedAsync(Guid callerId, ApiTokenRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.ProjectId is { } projectId && !await ProjectExistsAsync(projectId, cancellationToken))
        {
            return new ApiTokenOutcome.NotFound();
        }

        return await MintAsync(callerId, request, MaxName, AssistantSurface, cancellationToken);
    }

    /// <summary>
    /// A CI credential for a project the caller has already been gated on — <see cref="ProjectCiCredentialService"/>'s path.
    /// Its name is shorter than an administrator's token name may be, as the contract says.
    /// </summary>
    public Task<ApiTokenOutcome> MintCiAsync(Guid callerId, ApiTokenRequest request, CancellationToken cancellationToken) =>
        MintAsync(callerId, request, MaxCiName, ProjectSurface, cancellationToken);

    public async Task<ApiTokenOutcome> RevokeAsync(Guid callerId, Guid tokenId, CancellationToken cancellationToken)
    {
        if (await FindAsync(tokenId, cancellationToken) is not { } found)
        {
            return new ApiTokenOutcome.NotFound();
        }

        if (!(await directory.ReachOfAsync(callerId, cancellationToken)).IssueTokens)
        {
            return new ApiTokenOutcome.Forbidden();
        }

        return await WithdrawAsync(found, callerId, AdminSurface, cancellationToken);
    }

    /// <summary>Revokes one of the caller's own Agent tokens; anybody else's, or any other role's, is <see cref="ApiTokenOutcome.NotFound"/>.</summary>
    public async Task<ApiTokenOutcome> RevokeOwnedAsync(Guid callerId, Guid tokenId, CancellationToken cancellationToken) =>
        await FindAsync(tokenId, cancellationToken) is { } found && found.OwnerId == callerId && found.RoleId == PersistedRole.AgentId
            ? await WithdrawAsync(found, callerId, AssistantSurface, cancellationToken)
            : new ApiTokenOutcome.NotFound();

    internal static TokenView ViewOf(TokenEntity row, IReadOnlyDictionary<Guid, string> roleNames)
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(roleNames);
        return new TokenView(
            UtcInstant.Of(row.CreatedAt),
            UtcInstant.Of(row.ExpiresAt),
            row.Id,
            UtcInstant.Of(row.LastUsedAt),
            row.Name,
            row.OwnerId,
            row.ProjectId,
            UtcInstant.Of(row.RevokedAt),
            row.RoleId,
            roleNames[row.RoleId],
            row.TokenPrefix);
    }

    /// <summary>
    /// Every field error at once, or null. The baseline is refused by id, never by <c>assignable</c>: Agent is not
    /// assignable either and exists only to be carried by a token. An Agent token must expire — it lives on a laptop, where
    /// nobody remembers to revoke it; every other role may be open-ended.
    /// </summary>
    internal static async Task<IReadOnlyDictionary<string, IReadOnlyList<string>>?> ValidateAsync(
        ApiTokenRequest request, int maxName, DateTimeOffset now, Func<string, Task<bool>> liveNameExists,
        Func<Guid, Task<string?>> roleScopeOf)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(liveNameExists);
        ArgumentNullException.ThrowIfNull(roleScopeOf);
        var errors = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        var name = request.Name?.Trim() ?? string.Empty;
        if (name.Length == 0)
        {
            errors["name"] = ["Give the token a name, so it can be told apart when it has to be revoked."];
        }
        else if (name.Length > maxName)
        {
            errors["name"] = [$"Keep the name to {maxName} characters or fewer."];
        }
        else if (await liveNameExists(name))
        {
            errors["name"] = [$"This company already has a live token called \"{name}\". Revoke it first, or choose another name."];
        }

        if (request.RoleId is not { } roleId)
        {
            errors["roleId"] = ["Choose the role this token carries. It is not your own role: a token holds one role and nothing else."];
        }
        else if (roleId == PersistedRole.CompanyMemberId)
        {
            errors["roleId"] = ["That is the membership baseline every member holds, not a role a token can carry."];
        }
        else if (await roleScopeOf(roleId) is not { } scope)
        {
            errors["roleId"] = ["No such role."];
        }
        else if (scope == PersistedRoleScope.System)
        {
            errors["roleId"] = ["Instance-wide roles are not granted to tokens. They are held by people, through the operator CLI."];
        }

        if (request.ExpiresAt is { } expiresAt && expiresAt <= now)
        {
            errors["expiresAt"] = ["The expiry is in the past, so the token would be unusable the moment it was issued."];
        }
        else if (request.ExpiresAt is null && request.RoleId == PersistedRole.AgentId)
        {
            errors["expiresAt"] =
            [
                "An agent token has to expire. It lives on somebody's machine rather than in a pipeline, so choose a date you "
                + "would be willing to let it stop working on.",
            ];
        }

        return errors.Count == 0 ? null : errors;
    }

    private async Task<ApiTokenOutcome> MintAsync(
        Guid callerId, ApiTokenRequest request, int maxName, string surface, CancellationToken cancellationToken)
    {
        var companyId = companyContext.CompanyId ?? throw new CompanyContextMissingException();
        var now = time.GetUtcNow();
        var errors = await ValidateAsync(
            request,
            maxName,
            now,
            name => db.Set<TokenEntity>().AnyAsync(row => row.Name == name && row.RevokedAt == null, cancellationToken),
            roleId => db.Set<PersistedRole>().AsNoTracking()
                .Where(role => role.Id == roleId)
                .Select(role => role.Scope)
                .SingleOrDefaultAsync(cancellationToken));
        if (errors is not null)
        {
            return new ApiTokenOutcome.Invalid(errors);
        }

        if (request is not { RoleId: { } roleId, Name: { } name })
        {
            throw new InvalidOperationException("A validated token request names its role and its name.");
        }

        var secret = ApiTokenSecrets.NewSecret();
        var minted = TokenEntity.Issue(
            ids.NewId(), companyId, name.Trim(), secret, callerId, roleId, request.ProjectId, request.ExpiresAt, now);
        db.Add(minted.Token);
        db.Add(minted.Lookup);
        db.Add(AuditEventEntity.Record(
            ids.NewId(), companyId, minted.Token.ProjectId, callerId, token.Token?.TokenId, AuditIssued, AuditTarget,
            [minted.Token.Id], IssuedChanges(minted.Token), now));
        await db.SaveChangesAsync(cancellationToken);
        IdentityTelemetry.ApiTokensIssued.Add(1, new KeyValuePair<string, object?>("surface", surface));
        Issued(minted.Token.Id, minted.Token.RoleId, surface);
        return new ApiTokenOutcome.Issued(
            new IssuedApiTokenView(secret.Secret, ViewOf(minted.Token, await RoleNamesAsync(cancellationToken))));
    }

    /// <summary>Revokes a token its caller has already found and been allowed to revoke.</summary>
    public async Task<ApiTokenOutcome> WithdrawAsync(TokenEntity found, Guid actorId, string surface, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        if (!found.Revoke(now))
        {
            return new ApiTokenOutcome.Revoked();
        }

        db.Add(AuditEventEntity.Record(
            ids.NewId(), found.CompanyId, found.ProjectId, actorId, token.Token?.TokenId, AuditRevoked, AuditTarget, [found.Id], null, now));
        await db.SaveChangesAsync(cancellationToken);
        IdentityTelemetry.ApiTokensRevoked.Add(1, new KeyValuePair<string, object?>("surface", surface));
        Withdrawn(found.Id, surface);
        return new ApiTokenOutcome.Revoked();
    }

    private Task<TokenEntity?> FindAsync(Guid tokenId, CancellationToken cancellationToken) =>
        db.Set<TokenEntity>().SingleOrDefaultAsync(
            row => row.Id == tokenId && row.Purpose == ApiTokenPurpose.Api, cancellationToken);

    private Task<bool> ProjectExistsAsync(Guid projectId, CancellationToken cancellationToken) =>
        db.Set<ProjectEntity>().AnyAsync(project => project.Id == projectId, cancellationToken);

    private Task<Dictionary<Guid, string>> RoleNamesAsync(CancellationToken cancellationToken) =>
        db.Set<PersistedRole>().AsNoTracking().ToDictionaryAsync(role => role.Id, role => role.Name, cancellationToken);

    /// <summary>Prefix, never secret: the prefix is what lets a reader match the event to the row it is about.</summary>
    private static string IssuedChanges(TokenEntity row)
    {
        var changes = new JsonObject
        {
            ["name"] = row.Name,
            ["tokenPrefix"] = row.TokenPrefix,
            ["roleId"] = row.RoleId.ToString(),
        };
        if (row.ProjectId is { } projectId)
        {
            changes["projectId"] = projectId.ToString();
        }

        if (row.ExpiresAt is { } expiresAt)
        {
            changes["expiresAt"] = expiresAt.ToString("yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'", CultureInfo.InvariantCulture);
        }

        return changes.ToJsonString();
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "API token {TokenId} issued with role {RoleId} through the {Surface} surface")]
    private partial void Issued(Guid tokenId, Guid roleId, string surface);

    [LoggerMessage(Level = LogLevel.Information, Message = "API token {TokenId} revoked through the {Surface} surface")]
    private partial void Withdrawn(Guid tokenId, string surface);
}

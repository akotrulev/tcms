using Microsoft.EntityFrameworkCore;
using Npgsql;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Identity.Persistence;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using TokenEntity = Tcms.Identity.Persistence.ApiToken;

namespace Tcms.Identity;

internal sealed class AiTokens(
    TcmsDbContext db, ApiTokenService tokens, ICompanyContext companyContext, TimeProvider time, IIdGenerator ids) : IAiTokens
{
    /// <summary>The live-row and live-name indexes: two first sessions racing hit one or the other.</summary>
    private static readonly string[] InAppIndexes = ["api_token_in_app_assistant_idx", "api_token_name_idx"];

    public async Task<Guid> InAppAsync(Guid userId, Guid? projectId, CancellationToken cancellationToken)
    {
        if (await LiveInAppAsync(userId, projectId, cancellationToken) is { } held)
        {
            return held;
        }

        var row = TokenEntity.ForInAppAssistant(ids.NewId(), CompanyId, userId, projectId, time.GetUtcNow());
        db.Add(row);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsInAppRace(exception))
        {
            db.ChangeTracker.Clear();
            return await LiveInAppAsync(userId, projectId, cancellationToken)
                   ?? throw new InvalidOperationException("An in-app token row lost its race, and no row won it.", exception);
        }

        return row.Id;
    }

    public async Task<Guid> ServerAgentAsync(Guid projectId, CancellationToken cancellationToken)
    {
        if (await LiveServerAgentAsync(projectId, cancellationToken) is { } held)
        {
            return held.Id;
        }

        var row = TokenEntity.ForServerAgent(ids.NewId(), CompanyId, projectId, time.GetUtcNow());
        db.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return row.Id;
    }

    public async Task RevokeServerAgentAsync(Guid projectId, Guid actorId, CancellationToken cancellationToken)
    {
        if (await LiveServerAgentAsync(projectId, cancellationToken) is { } held)
        {
            await tokens.WithdrawAsync(held, actorId, ApiTokenService.ServerAgentSurface, cancellationToken);
        }
    }

    public async Task<CurrentAssistant?> CurrentAssistantAsync(Guid tokenId, CancellationToken cancellationToken) =>
        await db.Set<TokenEntity>().AsNoTracking()
            .Where(row => row.Id == tokenId && row.Purpose == ApiTokenPurpose.Api && row.RoleId == Persistence.Role.AgentId)
            .Select(row => new CurrentAssistant(row.Name, row.ProjectId, row.Id))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<bool> RevokeAssistantAsync(Guid callerId, Guid tokenId, CancellationToken cancellationToken) =>
        await tokens.RevokeOwnedAsync(callerId, tokenId, cancellationToken) is ApiTokenOutcome.Revoked;

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    private Task<Guid?> LiveInAppAsync(Guid userId, Guid? projectId, CancellationToken cancellationToken) =>
        db.Set<TokenEntity>()
            .Where(row => row.Purpose == ApiTokenPurpose.InAppAssistant && row.OwnerId == userId
                          && row.ProjectId == projectId && row.RevokedAt == null)
            .Select(row => (Guid?)row.Id)
            .SingleOrDefaultAsync(cancellationToken);

    private Task<TokenEntity?> LiveServerAgentAsync(Guid projectId, CancellationToken cancellationToken) =>
        db.Set<TokenEntity>().SingleOrDefaultAsync(
            row => row.Purpose == ApiTokenPurpose.ServerAgent && row.ProjectId == projectId && row.RevokedAt == null,
            cancellationToken);

    private static bool IsInAppRace(DbUpdateException exception) =>
        exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } violation
        && InAppIndexes.Contains(violation.ConstraintName, StringComparer.Ordinal);
}

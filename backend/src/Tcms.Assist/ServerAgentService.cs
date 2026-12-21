using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Tcms.Assist.Persistence;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Identity;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using AgentRow = Tcms.Assist.Persistence.ServerAgent;
using AgentView = Tcms.Http.Contract.ServerAgent;
using AiJobRow = Tcms.Assist.Persistence.AiJob;
using AuditEventEntity = Tcms.Tenancy.Persistence.AuditEvent;

namespace Tcms.Assist;

/// <summary>
/// A project's server agent: its settings, its sealed key and the token row its work is audited under. The endpoints have
/// asked the permission; the key is written here and read back by nothing but the gateway's claim.
/// </summary>
internal sealed partial class ServerAgentService(
    TcmsDbContext db,
    ServerAgentKeys keys,
    IAiTokens tokens,
    IProjectAccess access,
    ICompanyContext companyContext,
    ITokenContext token,
    IOptions<AssistOptions> options,
    TimeProvider time,
    IIdGenerator ids,
    ILogger<ServerAgentService> logger)
{
    private const long DefaultBudget = 2_000_000;
    private const string SettingsPermission = "project:settings";
    private const string AuditSaved = "server_agent.saved";
    private const string AuditRemoved = "server_agent.removed";
    private const string AuditTarget = "server_agent";

    public async Task<AgentView> ReadAsync(Guid userId, Guid projectId, CancellationToken cancellationToken)
    {
        var row = await db.Set<AgentRow>().AsNoTracking()
            .SingleOrDefaultAsync(agent => agent.ProjectId == projectId, cancellationToken);
        var maySeeHint = await access.CanDoAsync(userId, projectId, SettingsPermission, cancellationToken);
        return await ViewOfAsync(row, projectId, maySeeHint, cancellationToken);
    }

    public Task<bool> IsConfiguredAsync(Guid projectId, CancellationToken cancellationToken) =>
        db.Set<AgentRow>().AnyAsync(agent => agent.ProjectId == projectId, cancellationToken);

    public async Task<ServerAgentSave> SaveAsync(
        Guid userId, Guid projectId, ServerAgentBody body, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await LockAsync(projectId, cancellationToken);
        var row = await db.Set<AgentRow>().SingleOrDefaultAsync(agent => agent.ProjectId == projectId, cancellationToken);
        var (edit, errors) = ServerAgentEdit.Validate(body, options.Value.Models, row?.Provider);
        if (edit is null)
        {
            return new ServerAgentSave.Invalid(errors);
        }

        var now = time.GetUtcNow();
        var key = edit.ApiKey is { } apiKey ? keys.Seal(apiKey) : null;
        if (row is null)
        {
            row = AgentRow.SetUp(
                ids.NewId(), CompanyId, projectId, edit.Provider, edit.Model,
                key ?? throw new InvalidOperationException("A first save without a key passed validation."),
                edit.Enabled, edit.MonthlyTokenBudget, userId, now);
            db.Add(row);
        }
        else
        {
            row.Change(edit.Provider, edit.Model, key, edit.Enabled, edit.MonthlyTokenBudget, userId, now);
        }

        await tokens.ServerAgentAsync(projectId, cancellationToken);
        db.Add(Audit(AuditSaved, row, userId, Changes(row, key is not null), now));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        AssistTelemetry.ServerAgentChanges.Add(1, new KeyValuePair<string, object?>("change", "saved"));
        LogSaved(logger, projectId, row.Provider, row.Enabled, key is not null);
        return new ServerAgentSave.Saved(await ViewOfAsync(row, projectId, true, cancellationToken));
    }

    /// <summary>Deletes the settings and the key and revokes the token row. Removing none is not an error.</summary>
    public async Task RemoveAsync(Guid userId, Guid projectId, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await LockAsync(projectId, cancellationToken);
        if (await db.Set<AgentRow>().SingleOrDefaultAsync(agent => agent.ProjectId == projectId, cancellationToken) is not { } row)
        {
            return;
        }

        db.Remove(row);
        db.Add(Audit(AuditRemoved, row, userId, null, time.GetUtcNow()));
        await tokens.RevokeServerAgentAsync(projectId, userId, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        AssistTelemetry.ServerAgentChanges.Add(1, new KeyValuePair<string, object?>("change", "removed"));
        LogRemoved(logger, projectId);
    }

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    /// <summary>One writer a project at a time, until the transaction ends: two first saves would otherwise both insert.</summary>
    private Task LockAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var key = $"server_agent:{projectId:D}";
        return db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", cancellationToken);
    }

    private async Task<AgentView> ViewOfAsync(AgentRow? row, Guid projectId, bool maySeeHint, CancellationToken cancellationToken)
    {
        var today = time.GetUtcNow().UtcDateTime;
        var month = new DateOnly(today.Year, today.Month, 1);
        var spent = await db.Set<AiJobRow>()
            .Where(job => job.ProjectId == projectId && job.ServerAgentTokensMonth == month)
            .SumAsync(job => job.InputTokens + job.OutputTokens, cancellationToken);
        return row is null
            ? new AgentView(false, false, null, null, null, DefaultBudget, null, spent, null)
            : new AgentView(
                true,
                row.Enabled,
                maySeeHint ? row.KeyHint : null,
                row.KeyRefusedCode,
                row.Model,
                row.MonthlyTokenBudget,
                ContractEnum.Parse<ServerAgentProvider>(row.Provider),
                spent,
                new DateTimeOffset(DateTime.SpecifyKind(row.UpdatedAt, DateTimeKind.Utc)));
    }

    private AuditEventEntity Audit(string action, AgentRow row, Guid actorId, string? changes, DateTimeOffset now) =>
        AuditEventEntity.Record(
            ids.NewId(), row.CompanyId, row.ProjectId, actorId, token.Token?.TokenId, action, AuditTarget, [row.Id], changes, now);

    /// <summary>What was set, and whether the key was replaced: never the key or its hint.</summary>
    private static string Changes(AgentRow row, bool keyReplaced) =>
        new JsonObject
        {
            ["provider"] = row.Provider,
            ["model"] = row.Model,
            ["enabled"] = row.Enabled,
            ["monthlyTokenBudget"] = row.MonthlyTokenBudget,
            ["keyReplaced"] = keyReplaced,
        }.ToJsonString();

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Server agent saved for project {ProjectId}: provider {Provider}, enabled {Enabled}, key replaced {KeyReplaced}")]
    private static partial void LogSaved(ILogger logger, Guid projectId, string provider, bool enabled, bool keyReplaced);

    [LoggerMessage(Level = LogLevel.Information, Message = "Server agent removed from project {ProjectId}")]
    private static partial void LogRemoved(ILogger logger, Guid projectId);
}

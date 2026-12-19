using Microsoft.EntityFrameworkCore;
using Tcms.Project;
using Tcms.Tenancy.Persistence;
using ApiTokenEntity = Tcms.Identity.Persistence.ApiToken;
using AuditEventView = Tcms.Http.Contract.AuditEvent;
using AuditEventEntity = Tcms.Tenancy.Persistence.AuditEvent;
using ProjectEntity = Tcms.Project.Persistence.Project;

namespace Tcms.Identity;

/// <summary>
/// Reading the company's audit trail — the Java <c>AuditLogService</c>. The project trail costs <c>project:audit</c> after
/// project visibility (404, then 403: <c>readGranted</c>'s shape); the company trail costs <c>audit:view</c> at COMPANY
/// scope and is a superset. Newest first on <c>(occurred_at DESC, id DESC)</c>: acts in one transaction share a timestamp,
/// and without the second key a page repeats or skips rows.
/// </summary>
/// <remarks>
/// A project trail returns only that project's rows; a company-scope act (no project) is the company trail's. The actor's
/// name is the membership's, REMOVED included, so who did something survives their leaving; an actor who is a member of
/// nothing keeps their id and loses only the name; the token's name is read for token-driven acts.
/// </remarks>
internal sealed class AuditLogService(TcmsDbContext db, IProjectAccess access, IPermissionEvaluator permissions, AdminDirectory directory)
{
    public const string ReadProjectAudit = "project:audit";
    public const string ReadCompanyAudit = "audit:view";

    public async Task<AuditTrail> ForProjectAsync(Guid callerId, Guid projectId, AuditLogQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (!await db.Set<ProjectEntity>().AnyAsync(project => project.Id == projectId, cancellationToken)
            || !await access.CanViewAsync(callerId, projectId, cancellationToken))
        {
            return new AuditTrail.Unreachable();
        }

        if (!await access.CanDoAsync(callerId, projectId, ReadProjectAudit, cancellationToken))
        {
            return new AuditTrail.Denied();
        }

        return new AuditTrail.Allowed(await PageAsync(
            Filtered(query).Where(audit => audit.ProjectId == projectId), query, cancellationToken));
    }

    public async Task<AuditTrail> ForCompanyAsync(Guid callerId, AuditLogQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (!(await permissions.EvaluateCompanyWideAsync(callerId, cancellationToken)).Has(ReadCompanyAudit))
        {
            return new AuditTrail.Denied();
        }

        var rows = Filtered(query);
        if (query.ProjectId is { } projectId)
        {
            rows = rows.Where(audit => audit.ProjectId == projectId);
        }

        return new AuditTrail.Allowed(await PageAsync(rows, query, cancellationToken));
    }

    private IQueryable<AuditEventEntity> Filtered(AuditLogQuery query)
    {
        var rows = db.Set<AuditEventEntity>().AsNoTracking();
        if (query.ActorUserId is { } actor)
        {
            rows = rows.Where(audit => audit.ActorUserId == actor);
        }

        if (query.Action is { } action)
        {
            rows = rows.Where(audit => audit.Action == action);
        }

        if (query.OccurredAfter is { } after)
        {
            var bound = after.UtcDateTime;
            rows = rows.Where(audit => audit.OccurredAt >= bound);
        }

        if (query.OccurredBefore is { } before)
        {
            var bound = before.UtcDateTime;
            rows = rows.Where(audit => audit.OccurredAt <= bound);
        }

        return rows;
    }

    private async Task<AuditEventPage> PageAsync(IQueryable<AuditEventEntity> rows, AuditLogQuery query, CancellationToken cancellationToken)
    {
        var total = await rows.CountAsync(cancellationToken);
        var page = await rows
            .OrderByDescending(audit => audit.OccurredAt)
            .ThenByDescending(audit => audit.Id)
            .Skip(query.Page * query.Size)
            .Take(query.Size)
            .ToListAsync(cancellationToken);
        var people = await directory.PeopleByIdAsync(cancellationToken);
        var tokenIds = page.Select(audit => audit.ActorTokenId).OfType<Guid>().Distinct().ToList();
        var tokenNames = tokenIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await db.Set<ApiTokenEntity>().AsNoTracking()
                .Where(apiToken => tokenIds.Contains(apiToken.Id))
                .ToDictionaryAsync(apiToken => apiToken.Id, apiToken => apiToken.Name, cancellationToken);
        return new AuditEventPage(
            page.Select(audit => new AuditEventView(
                    audit.Action,
                    audit.ActorTokenId,
                    audit.ActorTokenId is { } tokenId ? tokenNames.GetValueOrDefault(tokenId) : null,
                    audit.ActorUserId,
                    audit.ActorUserId is { } actor ? people.GetValueOrDefault(actor)?.DisplayName : null,
                    audit.BulkOperationId,
                    audit.Changes,
                    audit.Id,
                    new DateTimeOffset(audit.OccurredAt, TimeSpan.Zero),
                    audit.ProjectId,
                    audit.TargetIds,
                    audit.TargetType))
                .ToList(),
            query.Page,
            query.Size,
            total);
    }
}

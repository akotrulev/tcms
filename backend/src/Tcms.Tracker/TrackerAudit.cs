using System.Text.Json.Nodes;
using Tcms.Http;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using AuditEventEntity = Tcms.Tenancy.Persistence.AuditEvent;

namespace Tcms.Tracker;

/// <summary>One <c>audit_event</c> row of this module, added to the caller's unit of work and saved with the write it records. A null user is automation.</summary>
internal sealed class TrackerAudit(TcmsDbContext db, ICompanyContext companyContext, ITokenContext token, IIdGenerator ids)
{
    public void Record(
        Guid projectId, Guid? userId, string action, string targetType, Guid targetId, JsonObject changes, DateTimeOffset now) =>
        db.Add(AuditEventEntity.Record(
            ids.NewId(),
            companyContext.CompanyId ?? throw new CompanyContextMissingException(),
            projectId,
            userId,
            token.Token?.TokenId,
            action,
            targetType,
            [targetId],
            changes.ToJsonString(),
            now));
}

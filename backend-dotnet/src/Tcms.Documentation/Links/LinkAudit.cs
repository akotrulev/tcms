using System.Text.Json.Nodes;
using Tcms.Documentation.Persistence;
using Tcms.Http;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using AuditEventEntity = Tcms.Tenancy.Persistence.AuditEvent;

namespace Tcms.Documentation.Links;

/// <summary>
/// The audit row of a block link or an external link, added to the caller's unit of work. One set of actions for both writers, so
/// a reader of the trail filters for what happened to traceability without knowing there are two.
/// </summary>
internal sealed class LinkAudit(TcmsDbContext db, ITokenContext token, IIdGenerator ids)
{
    public const string Created = "doc_link.created";
    public const string Deleted = "doc_link.deleted";
    public const string Relabelled = "doc_link.relabelled";

    public void Add(DocLink link, Guid projectId, Guid actorId, string action, JsonObject changes, DateTimeOffset now) =>
        db.Add(AuditEventEntity.Record(
            ids.NewId(), link.CompanyId, projectId, actorId, token.Token?.TokenId, action, "doc_link", [link.Id],
            changes.ToJsonString(), now));
}

using System.Text.Json.Nodes;
using Tcms.Http;
using Tcms.Repository.Suites;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using AuditEventEntity = Tcms.Tenancy.Persistence.AuditEvent;

namespace Tcms.Repository.Cases;

/// <summary>
/// Deleting one case (the Java <c>CaseDeleteService</c>). Soft: <c>deleted_at</c> is stamped and everything else is kept, because a past
/// run pinned the version it executed and results reference the steps. <c>case:delete</c> is <c>OWN</c>-qualified in the roles spec: held
/// for the caller's own cases, or for everybody's — the gate, not this class, knows which, and asks about this row's author.
/// </summary>
/// <remarks>
/// The holders are read BEFORE the case goes: once it is deleted no arm holds it, and a suite that held it would stay pinned to a
/// composition it no longer has. The suite's own status and the suite itself are left alone.
/// </remarks>
internal sealed class CaseDeleteService(
    TcmsDbContext db,
    ProjectScope scope,
    SuiteVersions suiteVersions,
    ICompanyContext companyContext,
    ITokenContext token,
    TimeProvider time,
    IIdGenerator ids)
{
    private const string DeleteCase = "case:delete";
    private const string AuditAction = "case.deleted";
    private const string AuditTarget = "case";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public Task<CaseWrite> DeleteAsync(Guid userId, Guid projectId, Guid caseId, CancellationToken cancellationToken) =>
        CaseWriteTrace.RunAsync("delete", CompanyId, userId, projectId, async () =>
            await scope.WriteGateAsync(userId, projectId, DeleteCase, cancellationToken) switch
            {
                ProjectScope.Gate.Allowed => await ApplyAsync(userId, projectId, caseId, cancellationToken),
                ProjectScope.Gate.Denied => new CaseWrite.Forbidden(),
                _ => new CaseWrite.NotFound(),
            });

    private async Task<CaseWrite> ApplyAsync(Guid userId, Guid projectId, Guid caseId, CancellationToken cancellationToken)
    {
        if (await CaseRows.TrackedLiveInProjectAsync(db, projectId, caseId, cancellationToken) is not { } row)
        {
            return new CaseWrite.NotFound();
        }

        if (!await scope.HoldsOnAuthoredAsync(userId, projectId, DeleteCase, row.CreatedBy, cancellationToken))
        {
            return new CaseWrite.NotTheAuthor();
        }

        var suitesBefore = await suiteVersions.HoldersBeforeAsync([row.Id], cancellationToken);
        var now = time.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        row.SoftDelete(userId, now);
        await db.SaveChangesAsync(cancellationToken);
        await suiteVersions.ReconcileAfterCaseWriteAsync(projectId, suitesBefore, [row.Id], userId, now, cancellationToken);

        // The key and the title: the key is what an audit reader recognises the case by, and the title is here because a deleted case's
        // is otherwise recoverable only by reading a soft-deleted row. Built as a document, never concatenated: a quote in a title would be a malformed one.
        db.Add(AuditEventEntity.Record(
            ids.NewId(), CompanyId, projectId, userId, token.Token?.TokenId, AuditAction, AuditTarget, [row.Id],
            new JsonObject { ["key"] = row.Key, ["title"] = row.Title }.ToJsonString(), now));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        RepositoryTelemetry.CasesWritten.Add(1, new KeyValuePair<string, object?>(RepositoryTelemetry.Operation, "delete"));
        return new CaseWrite.Deleted();
    }
}

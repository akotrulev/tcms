using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using DefectLinkRow = Tcms.Execution.Persistence.DefectLink;
using TestExecutionRow = Tcms.Execution.Persistence.TestExecution;

namespace Tcms.Execution.Defects;

/// <summary>
/// Writes the <c>defect_link</c> for an issue filed in a tracker, if nobody else did — the Java <c>TrackerDefectLinkBackstop</c>.
/// The client files the issue and then links it in two calls; this covers a crash between them. Delivery is at least once, so
/// the one write is looked up first on the columns of <c>defect_link_execution_key_idx</c>.
/// </summary>
internal sealed class TrackerDefectLinkBackstop(TcmsDbContext db, TimeProvider time, IIdGenerator ids)
    : IOutboxHandler<TrackerIssueCreatedPayload>
{
    public async Task HandleAsync(OutboxMessage message, TrackerIssueCreatedPayload payload, CancellationToken cancellationToken)
    {
        // No execution, or one deleted since the issue was filed: there is no row to write, and a retry cannot make one.
        if (payload.ExecutionId is not { } executionId
            || !await db.Set<TestExecutionRow>().AnyAsync(execution => execution.Id == executionId, cancellationToken)
            || await db.Set<DefectLinkRow>().AnyAsync(
                link => link.ExecutionId == executionId
                    && link.Provider == payload.Provider
                    && link.ExternalKey == payload.ExternalKey,
                cancellationToken))
        {
            return;
        }

        db.Add(DefectLinkRow.To(
            ids.NewId(), message.CompanyId, executionId, payload.Provider, payload.ExternalKey, payload.Url,
            payload.CreatedBy, time.GetUtcNow()));
        await db.SaveChangesAsync(cancellationToken);
    }
}

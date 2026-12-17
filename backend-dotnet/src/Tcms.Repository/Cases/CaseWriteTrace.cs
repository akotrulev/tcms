using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Tcms.Http.Telemetry;

namespace Tcms.Repository.Cases;

/// <summary>
/// The span every case write shares: <c>repository.case.write</c> tagged with the operation, the ids and the outcome, and
/// No title, key, step text or comment goes into it. A lost write race is the same <c>Stale</c> as a stale <c>If-Match</c>; the
/// transaction has rolled back by the time the exception exists. The metric is the service's, counted once the commit has landed.
/// </summary>
internal static class CaseWriteTrace
{
    public static async Task<CaseWrite> RunAsync(
        string operation, Guid companyId, Guid userId, Guid projectId, Func<Task<CaseWrite>> write)
    {
        ArgumentNullException.ThrowIfNull(write);
        using var activity = RepositoryTelemetry.Source.StartActivity(RepositoryTelemetry.CaseWriteSpan);
        activity?.SetTag(RepositoryTelemetry.Operation, operation);
        activity?.SetTag(TelemetryAttributes.CompanyId, companyId);
        activity?.SetTag(TelemetryAttributes.ProjectId, projectId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        try
        {
            var outcome = await write();
            activity?.SetTag(TelemetryAttributes.Outcome, outcome.Name);
            return outcome;
        }
        catch (DbUpdateConcurrencyException)
        {
            activity?.SetTag(TelemetryAttributes.Outcome, "stale");
            return new CaseWrite.Stale();
        }
        catch (Exception failure)
        {
            activity.Failed(failure);
            throw;
        }
    }
}

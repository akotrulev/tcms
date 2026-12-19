using Tcms.Http.Telemetry;
using Tcms.Tenancy;

namespace Tcms.Documentation;

/// <summary>One write of an artifact or a file under its span, which carries the ids, the given tags and the outcome.</summary>
internal sealed class WriteSpan(ICompanyContext companyContext)
{
    public async Task<TOutcome> RunAsync<TOutcome>(
        string span, Guid userId, Guid projectId, KeyValuePair<string, string> tag, Func<Task<TOutcome>> write)
        where TOutcome : IWriteOutcome
    {
        using var activity = DocumentationTelemetry.Source.StartActivity(span);
        activity?.SetTag(TelemetryAttributes.CompanyId, companyContext.CompanyId);
        activity?.SetTag(TelemetryAttributes.ProjectId, projectId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        activity?.SetTag(tag.Key, tag.Value);
        try
        {
            var outcome = await write();
            activity?.SetTag(TelemetryAttributes.Outcome, outcome.Name);
            return outcome;
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            activity.Failed(failure);
            throw;
        }
    }
}

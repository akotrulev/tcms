using Tcms.Http.Telemetry;
using Tcms.Tenancy;

namespace Tcms.Documentation.Links;

/// <summary>One link write under the <c>documentation.link.write</c> span, counted when it wrote a row.</summary>
internal sealed class LinkTrace(ICompanyContext companyContext)
{
    public async Task<TOutcome> RunAsync<TOutcome>(
        string kind, string operation, Guid userId, Guid projectId, Func<Task<TOutcome>> write)
        where TOutcome : LinkOutcome
    {
        using var activity = DocumentationTelemetry.Source.StartActivity(DocumentationTelemetry.LinkWriteSpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, companyContext.CompanyId);
        activity?.SetTag(TelemetryAttributes.ProjectId, projectId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        activity?.SetTag(DocumentationTelemetry.KindTag, kind);
        activity?.SetTag(DocumentationTelemetry.OperationTag, operation);
        try
        {
            var outcome = await write();
            activity?.SetTag(TelemetryAttributes.Outcome, outcome.Name);
            if (outcome.Wrote)
            {
                DocumentationTelemetry.CountLinks(1, kind, operation);
            }

            return outcome;
        }
        catch (Exception failure)
        {
            activity.Failed(failure);
            throw;
        }
    }
}

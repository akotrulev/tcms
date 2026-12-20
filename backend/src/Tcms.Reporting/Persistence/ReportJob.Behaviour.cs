namespace Tcms.Reporting.Persistence;

public sealed partial class ReportJob
{
    // report_job.status. A job only moves forwards: a re-request is a new row, never a way back to PENDING.
    internal const string Pending = "PENDING";
    internal const string Running = "RUNNING";
    internal const string Completed = "COMPLETED";
    internal const string Failed = "FAILED";

    /// <summary>One queued request. The moves to the other three states are the conditional updates of <c>ReportJobRows</c>.</summary>
    /// <param name="id">The row's id, which the client polls.</param>
    /// <param name="companyId">The owning company.</param>
    /// <param name="projectId">The project the report is about.</param>
    /// <param name="definitionId">The saved report it came from, or null for an ad-hoc request.</param>
    /// <param name="type">A type this server can compute.</param>
    /// <param name="format">A format this server can render.</param>
    /// <param name="parameters">What the report is computed over, as JSON object text.</param>
    /// <param name="requestedBy">Who asked.</param>
    /// <param name="idempotencyKey">The request's <c>Idempotency-Key</c>, or null when none was sent.</param>
    /// <param name="now">When it was asked for.</param>
    internal static ReportJob Request(
        Guid id,
        Guid companyId,
        Guid projectId,
        Guid? definitionId,
        string type,
        ReportFormat format,
        string parameters,
        Guid requestedBy,
        string? idempotencyKey,
        DateTimeOffset now) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            ProjectId = projectId,
            DefinitionId = definitionId,
            Type = type,
            Format = format.ToString(),
            Parameters = parameters,
            Status = Pending,
            RequestedBy = requestedBy,
            CreatedIdempotencyKey = idempotencyKey,
            RequestedAt = now.UtcDateTime,
        };
}

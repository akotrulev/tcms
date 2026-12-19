using Tcms.Http.Contract;

namespace Tcms.Reporting;

/// <summary>What a report request came to: the Java <c>ReportJobService.Outcome</c>.</summary>
public abstract record ReportJobRequest
{
    private ReportJobRequest()
    {
    }

    /// <summary>The caller cannot reach the project.</summary>
    public sealed record NotFound : ReportJobRequest;

    /// <summary>The caller sees the project and may not export its reports.</summary>
    public sealed record Forbidden : ReportJobRequest;

    public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : ReportJobRequest;

    public sealed record Accepted(ReportJob Job) : ReportJobRequest;

    /// <summary>A replayed <c>Idempotency-Key</c>: the job it already made, and nothing queued.</summary>
    public sealed record Replayed(ReportJob Job) : ReportJobRequest;
}

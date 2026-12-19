namespace Tcms.Reporting;

/// <summary>Accepting a report request: the Java <c>ReportJobService</c>. Plan 031 B7 implements it.</summary>
/// <remarks>The caller has set the company and opened no transaction: the call is its own unit of work.</remarks>
public interface IReportJobService
{
    /// <summary>
    /// Queues a job for <paramref name="userId"/>, or answers why not. <paramref name="format"/> and
    /// <paramref name="parameters"/> are the request's own text, so an unrenderable and an unspellable format are worded once.
    /// </summary>
    Task<ReportJobRequest> RequestAsync(
        Guid userId,
        Guid projectId,
        Guid? definitionId,
        string? type,
        string? format,
        string? parameters,
        string? idempotencyKey,
        CancellationToken cancellationToken);
}

namespace Tcms.Tracker.Issues;

/// <summary>Creating an issue. Public so the host's <c>seed-demo-data</c> writes through it (plan 033 D14).</summary>
public interface IIssueWriteService
{
    Task<IssueWrite> CreateAsync(Guid userId, IssueBody body, string? idempotencyKey, CancellationToken cancellationToken);
}

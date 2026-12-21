namespace Tcms.Tracker.Issues;

/// <summary>Setting the Blocked mark. Public so the host's <c>seed-demo-data</c> marks its demo card through the rule (plan 033 D25).</summary>
public interface IIssueBlockService
{
    Task<IssueWrite> BlockAsync(Guid userId, string key, string? reason, CancellationToken cancellationToken);
}

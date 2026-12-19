namespace Tcms.Repository.Health;

/// <summary>The Java <c>CaseCompleteness</c>: <c>incomplete</c>, an approved case with no steps, no expected result or no classification.</summary>
public interface ICaseCompleteness
{
    Task<int> RecomputeIncompleteAsync(DateTimeOffset now, CancellationToken cancellationToken);
}

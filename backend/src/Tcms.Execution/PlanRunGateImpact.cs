using Tcms.Http.Contract;
using Tcms.Project;

namespace Tcms.Execution;

/// <summary>
/// The Java <c>PlanRunGateImpact</c>: <c>execution</c>'s half of a project's review impact — the plans the run gate would stop from
/// running. It contributes no draft documentation pages.
/// </summary>
internal sealed class PlanRunGateImpact(ICaseFacts cases) : IReviewImpactSource
{
    public Task<int> DraftDocPagesAsync(Guid projectId, CancellationToken cancellationToken) => Task.FromResult(0);

    public async Task<IReadOnlyList<PlansBlockedFromRunning>> PlansBlockedFromRunningAsync(
        Guid projectId, ReviewSettings settings, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return settings.RequireApprovedCaseForRun
            ? await cases.PlansBlockedByUnapprovedCasesAsync(projectId, cancellationToken)
            : [];
    }
}

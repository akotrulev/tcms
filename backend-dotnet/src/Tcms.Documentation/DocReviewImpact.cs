using Microsoft.EntityFrameworkCore;
using Tcms.Documentation.Persistence;
using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Tenancy.Persistence;
using DocPageRow = Tcms.Documentation.Persistence.DocPage;

namespace Tcms.Documentation;

/// <summary>
/// The Java <c>DocReviewImpact</c>: this module's half of a project's review impact — its live DRAFT pages. It blocks no plan from
/// running.
/// </summary>
internal sealed class DocReviewImpact(TcmsDbContext db) : IReviewImpactSource
{
    public Task<int> DraftDocPagesAsync(Guid projectId, CancellationToken cancellationToken) =>
        Drafts(projectId).CountAsync(cancellationToken);

    public Task<IReadOnlyList<PlansBlockedFromRunning>> PlansBlockedFromRunningAsync(
        Guid projectId, ReviewSettings settings, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<PlansBlockedFromRunning>>([]);

    internal IQueryable<DocPageRow> Drafts(Guid projectId) =>
        db.Set<DocPageRow>().AsNoTracking()
            .Where(page => page.ProjectId == projectId && page.Status == DocPageStatuses.Draft && page.DeletedAt == null);
}

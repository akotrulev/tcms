using Microsoft.EntityFrameworkCore;
using Npgsql;
using Tcms.Documentation.Links;
using Tcms.Documentation.Pages;
using Tcms.Documentation.Persistence;
using Tcms.Tenancy.Persistence;
using DocPageRow = Tcms.Documentation.Persistence.DocPage;
using DocPageView = Tcms.Http.Contract.DocPage;

namespace Tcms.Documentation.Plans;

/// <summary>
/// A test plan's document — the Java <c>PlanDocumentService</c>. A plan adopts a page that already exists and releases it again;
/// it is an ordinary page, edited as one. So both writes cost <c>project:contribute</c>, and the read is every documentation read's.
/// </summary>
internal sealed class PlanDocumentService(
    TcmsDbContext db,
    ProjectScope scope,
    PlanFacts plans,
    DocPageService pages,
    DocPageWriteService writes,
    LinkTrace trace)
{
    private const string Kind = DocumentationTelemetry.PlanDocumentKind;
    private const string Contribute = "project:contribute";
    private const string SubjectIndex = "uq_doc_page_subject";

    /// <summary>Null for an unreachable project and for a plan with no document, which are one bodiless 404.</summary>
    public async Task<DocPageView?> FindAsync(Guid userId, Guid projectId, Guid planId, CancellationToken cancellationToken) =>
        await scope.IsVisibleAsync(userId, projectId, cancellationToken)
        && await OfPlan(projectId, planId).AsNoTracking().SingleOrDefaultAsync(cancellationToken) is { } page
            ? await pages.RenderAsync(page, cancellationToken)
            : null;

    /// <summary>
    /// Permission, then the plan, then the page, then whether either end is taken: each step asks only what the one before earned.
    /// The plan's own document is reported before the page's other plan, being the one the caller can act on.
    /// </summary>
    public Task<PlanDocumentWrite> LinkAsync(
        Guid userId, Guid projectId, Guid planId, Guid? pageId, CancellationToken cancellationToken) =>
        trace.RunAsync<PlanDocumentWrite>(Kind, DocumentationTelemetry.Create, userId, projectId, async () =>
        {
            if (pageId is not { } offered)
            {
                return new PlanDocumentWrite.Invalid();
            }

            if (await RefusalAsync(userId, projectId, cancellationToken) is { } refused)
            {
                return refused;
            }

            if (!await plans.IsLiveInProjectAsync(projectId, planId, cancellationToken)
                || await db.Set<DocPageRow>().SingleOrDefaultAsync(
                    row => row.Id == offered && row.ProjectId == projectId && row.DeletedAt == null, cancellationToken) is not { } page)
            {
                return new PlanDocumentWrite.NotFound();
            }

            if (await OfPlan(projectId, planId).AsNoTracking().SingleOrDefaultAsync(cancellationToken) is { } existing)
            {
                return new PlanDocumentWrite.AlreadyExists(existing.Id, existing.Key);
            }

            if (page.SubjectId is { } other)
            {
                return new PlanDocumentWrite.TakenByAnotherPlan(
                    other, await plans.FindAnyKeyInProjectAsync(projectId, other, cancellationToken));
            }

            try
            {
                await writes.AdoptAsync(page, DocSubjectTypes.TestPlan, planId, userId, cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                return new PlanDocumentWrite.Stale();
            }
            catch (DbUpdateException race) when (race.InnerException is PostgresException { ConstraintName: SubjectIndex })
            {
                // Another adopt gave this plan its document between the check above and this write.
                var winner = await OfPlan(projectId, planId).AsNoTracking().SingleAsync(cancellationToken);
                return new PlanDocumentWrite.AlreadyExists(winner.Id, winner.Key);
            }

            return new PlanDocumentWrite.Linked(await pages.RenderAsync(page, cancellationToken));
        });

    /// <summary>Releases the document and keeps the page. Nothing linked is a 404, not a 204 for an unlink that unlinked nothing.</summary>
    public Task<PlanDocumentWrite> UnlinkAsync(Guid userId, Guid projectId, Guid planId, CancellationToken cancellationToken) =>
        trace.RunAsync<PlanDocumentWrite>(Kind, DocumentationTelemetry.Delete, userId, projectId, async () =>
        {
            if (await RefusalAsync(userId, projectId, cancellationToken) is { } refused)
            {
                return refused;
            }

            if (!await plans.IsLiveInProjectAsync(projectId, planId, cancellationToken)
                || await OfPlan(projectId, planId).SingleOrDefaultAsync(cancellationToken) is not { } page)
            {
                return new PlanDocumentWrite.NotFound();
            }

            try
            {
                await writes.ReleaseAsync(page, userId, cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                return new PlanDocumentWrite.Stale();
            }

            return new PlanDocumentWrite.Unlinked();
        });

    private async Task<PlanDocumentWrite?> RefusalAsync(Guid userId, Guid projectId, CancellationToken cancellationToken) =>
        await scope.GateAsync(userId, projectId, Contribute, cancellationToken) switch
        {
            ProjectScope.Gate.Allowed => null,
            ProjectScope.Gate.Denied => new PlanDocumentWrite.Forbidden(),
            _ => new PlanDocumentWrite.NotFound(),
        };

    private IQueryable<DocPageRow> OfPlan(Guid projectId, Guid planId) =>
        db.Set<DocPageRow>().Where(page => page.ProjectId == projectId
            && page.SubjectType == DocSubjectTypes.TestPlan
            && page.SubjectId == planId
            && page.DeletedAt == null);
}

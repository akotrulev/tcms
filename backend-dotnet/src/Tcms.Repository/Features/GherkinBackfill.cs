using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Project;
using Tcms.Repository.Cases;
using Tcms.Repository.Persistence;
using Tcms.Repository.Suites;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using ClassificationDimension = Tcms.Http.Contract.ClassificationDimension;
using StepRow = Tcms.Repository.Persistence.TestStep;
using TestCaseRow = Tcms.Repository.Persistence.TestCase;

namespace Tcms.Repository.Features;

/// <summary>
/// The service behind <c>migrate-gherkin-source</c> (the Java <c>GherkinBackfill</c>): a case authored before §255 has its procedure only in the
/// <c>gherkin_source</c> blob, and this reads it through the one parser and writes the step rows and the version the edit would have written. The
/// verb that calls it, and its report on stdout, are plan 033's.
/// </summary>
/// <remarks>
/// One transaction per case, so a failure on the four-hundredth leaves the first three hundred and ninety-nine migrated and says which was refused.
/// A migration is not an authoring act and a case that is already migrated is not an error: a re-run reports it and writes nothing, so the command
/// is safe to repeat. The classification vocabulary is read once per project, which is why a project the ACTOR cannot see is refused rather than
/// migrated: a snapshot rendered from "no vocabulary" would record every classified case as unclassified, a false version row and worse than none.
/// </remarks>
internal sealed class GherkinBackfill(
    TcmsDbContext db,
    ProjectScope scope,
    IProjectClassification classification,
    CaseSteps steps,
    CaseClassifications classifications,
    CaseConditions conditions,
    CaseRenderer renderer,
    CaseVersions versions,
    ICompanyContext companyContext,
    TimeProvider time)
{
    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    /// <summary>One project's live suites and vocabulary, read once for all its cases.</summary>
    private sealed record Context(Guid ProjectId, IReadOnlyList<Persistence.Suite> LiveSuites, IReadOnlyList<ClassificationDimension> Vocabularies);

    private sealed record Candidate(Guid CaseId, Guid ProjectId, string CaseKey);

    /// <param name="actorUserId">The author of every version written: a backfill writes versions and needs one.</param>
    /// <param name="dryRun">Reports what would be migrated and writes nothing.</param>
    public async Task<GherkinBackfillReport> RunAsync(Guid actorUserId, bool dryRun, CancellationToken cancellationToken)
    {
        if (actorUserId == Guid.Empty)
        {
            throw new ArgumentException("A backfill writes versions and needs an author.", nameof(actorUserId));
        }

#pragma warning disable CS0612 // gherkin_source is deprecated since §255; the backfill is the one reader left.
        var candidates = await db.Set<TestCaseRow>().AsNoTracking()
            .Where(row => row.StepFormat == nameof(Http.Contract.StepFormat.GHERKIN)
                && row.GherkinSource != null && row.GherkinSource.Trim().Length > 0 && row.DeletedAt == null)
            .OrderBy(row => row.ProjectId).ThenBy(row => row.KeySeq)
            .Select(row => new Candidate(row.Id, row.ProjectId, row.Key))
            .ToListAsync(cancellationToken);
#pragma warning restore CS0612

        // Grouped so the per-project reads happen once per project rather than once per case. Ordered as the query was, so two runs read the same.
        var entries = new List<GherkinBackfillReport.Entry>(candidates.Count);
        foreach (var project in candidates.GroupBy(candidate => candidate.ProjectId))
        {
            if (await ContextForAsync(actorUserId, project.Key, cancellationToken) is not { } context)
            {
                // The one refusal about the OPERATOR rather than the text: the fix is a grant on the actor, not a change here.
                entries.AddRange(project.Select(candidate => GherkinBackfillReport.Entry.NotMigrated(candidate.CaseKey, "the actor cannot see this case's project")));
                continue;
            }

            foreach (var candidate in project)
            {
                entries.Add(await MigrateOneAsync(candidate, actorUserId, context, dryRun, cancellationToken));
                db.ChangeTracker.Clear();
            }
        }

        return new GherkinBackfillReport(dryRun, entries);
    }

    private async Task<Context?> ContextForAsync(Guid actorUserId, Guid projectId, CancellationToken cancellationToken) =>
        await scope.IsVisibleAsync(actorUserId, projectId, cancellationToken)
            ? new Context(
                projectId,
                await LiveSuites.OfProjectAsync(db, projectId, cancellationToken),
                await classification.VocabularyAsync(projectId, cancellationToken))
            : null;

    private async Task<GherkinBackfillReport.Entry> MigrateOneAsync(
        Candidate candidate, Guid actorUserId, Context context, bool dryRun, CancellationToken cancellationToken)
    {
        var row = await CaseRows.TrackedLiveInProjectAsync(db, context.ProjectId, candidate.CaseId, cancellationToken);
        var hasSteps = row is not null && await db.Set<StepRow>().AnyAsync(step => step.CaseId == row.Id, cancellationToken);
        var validation = row is null || hasSteps ? null : await ValidationFactsAsync(row, context, cancellationToken);

#pragma warning disable CS0612
        var decision = GherkinBackfillPlan.Decide(
            candidate.CaseKey,
            row is not null,
            hasSteps,
            row?.GherkinSource,
            row is null ? null : CaseEdit.AsRequest(row, []),
            request => CaseEdit.Validate(request, validation!));
#pragma warning restore CS0612
        if (decision.Final is { } final)
        {
            return final;
        }

        var edit = decision.Edit!;
        if (dryRun)
        {
            return GherkinBackfillReport.Entry.Migrated(candidate.CaseKey, edit.Steps.Count, decision.Note);
        }

        await using var transaction = await WriteTransaction.BeginAsync(db, cancellationToken);
        await steps.ReconcileAsync(row!.Id, edit.Steps, cancellationToken);

        // Decided after the rows are reconciled and stamped before the render, the order CaseUpdateService and CaseBulkService both use: the
        // snapshot and the version number have to be one render carrying one number, or the history says something the row does not.
        var versionDecision = await versions.DecideAsync(row, edit, cancellationToken);
        row.AdvanceVersion(versionDecision.VersionNo);
        await db.SaveChangesAsync(cancellationToken);

        var view = await renderer.RenderAsync(CompanyId, row, context.LiveSuites, context.Vocabularies, cancellationToken);
        versions.Write(row, edit, versionDecision, view, actorUserId, time.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return GherkinBackfillReport.Entry.Migrated(candidate.CaseKey, edit.Steps.Count, decision.Note);
    }

    /// <summary>
    /// What the edit rules consult for this case. The request's classification, conditions and declines are all null ("leave alone"), so only the
    /// stored halves matter, and the retention bound is the stored declines themselves, "retain all of it" (§192): always read, because an empty one
    /// would reconstruct every migrated case as declining nothing. Zero step rows is the precondition for being here, so no step id is adoptable.
    /// </summary>
    private async Task<CaseEditContext> ValidationFactsAsync(TestCaseRow row, Context context, CancellationToken cancellationToken)
    {
        var declined = await conditions.StoredDeclinedIdsAsync(row.Id, cancellationToken);
        return new CaseEditContext(
            context.LiveSuites.Select(suite => suite.Id).ToHashSet(),
            new HashSet<Guid>(),
            ClassificationVocabulary.None,
            (await classifications.LiveValueIdsOfAsync(row.Id, context.Vocabularies, cancellationToken)).ToHashSet(),
            new HashSet<Guid>(),
            await conditions.LiveAttachedIdsOfAsync(row.Id, SuiteCondition.Pre, cancellationToken),
            await conditions.LiveAttachedIdsOfAsync(row.Id, SuiteCondition.Post, cancellationToken),
            new HashSet<Guid>(),
            declined.ToHashSet(),
            declined,
            await CaseRows.TakenAmongAsync(db, CaseEdit.TrimToNull(row.AutomationKey), row.Id, cancellationToken),
            null,
            [],
            CaseEdit.ProcedureRule.Deferred);
    }
}

using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Project;
using Tcms.Repository.Persistence;
using Tcms.Repository.Suites;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using AuditEventEntity = Tcms.Tenancy.Persistence.AuditEvent;
using ReviewSubjectType = Tcms.Project.ReviewSubjectType;
using TestCaseRow = Tcms.Repository.Persistence.TestCase;

namespace Tcms.Repository.Cases;

/// <summary>
/// Editing one case — the first write in the product, and the path every later one is measured against (the Java <c>CaseUpdateService</c>).
/// </summary>
/// <remarks>
/// <para>
/// The permission is <c>project:contribute</c>, not <c>OWN</c>-qualified: editing is producing, and a Member who spots a wrong expected
/// result in a colleague's case must be able to fix it. The gate is the write gate, not the read one, because every role holds
/// <c>project:read</c>, a CI credential's included, and a write gated like a read is a write that credential may perform.
/// </para>
/// <para>
/// Two concurrency checks catch two races. <c>If-Match</c> against the stored <c>lockVersion</c> catches the stale editor, which the
/// token alone cannot see: the row is loaded fresh in this transaction, so its version always matches itself. The
/// <c>lock_version</c> concurrency token catches two saves that both passed that check and then interleaved; its failure is the
/// same 409, mapped by <see cref="CaseWriteTrace"/> once the transaction has rolled back. Omitting <c>If-Match</c> skips only the first,
/// which is last-write-wins and right for a caller with no prior read.
/// </para>
/// <para>
/// The case row, its content, the version row, the suites' compositions, the cleared draft and the audit rows are one transaction: an edit
/// with no version row is a hole in history exactly where something changed.
/// </para>
/// </remarks>
internal sealed class CaseUpdateService(
    TcmsDbContext db,
    ProjectScope scope,
    IProjectClassification classification,
    ConditionLibrary library,
    CaseConditions conditions,
    CaseClassifications classifications,
    CaseContentWriter content,
    CaseRenderer renderer,
    CaseVersions versions,
    SuiteVersions suiteVersions,
    IReviewLadder reviews,
    ICompanyContext companyContext,
    ITokenContext token,
    TimeProvider time,
    IIdGenerator ids)
{
    private const string Contribute = "project:contribute";
    private const string AuditAction = "case.updated";

    /// <summary>§6g's RE_REVIEW demotion: a verb of its own, because an approval that ended is the fact somebody comes looking for.</summary>
    private const string AuditActionReReview = "case.re_review_required";

    private const string AuditTarget = "test_case";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    /// <param name="sent">The body as it bound: every absent member is null, which is why it is never used alone.</param>
    /// <param name="body">The same body, still able to say which members it carried.</param>
    /// <param name="expectedLockVersion">The parsed <c>If-Match</c>, or null when the header was absent.</param>
    public Task<CaseWrite> UpdateAsync(
        Guid userId,
        Guid projectId,
        Guid caseId,
        CaseRequest sent,
        PatchBody body,
        long? expectedLockVersion,
        CancellationToken cancellationToken) =>
        CaseWriteTrace.RunAsync("update", CompanyId, userId, projectId, async () =>
            await scope.WriteGateAsync(userId, projectId, Contribute, cancellationToken) switch
            {
                ProjectScope.Gate.Allowed => await ApplyAsync(userId, projectId, caseId, sent, body, expectedLockVersion, cancellationToken),
                ProjectScope.Gate.Denied => new CaseWrite.Forbidden(),
                _ => new CaseWrite.NotFound(),
            });

    /// <summary>
    /// Whether the stored case says how it is run. Read off the STORED row and never off the payload: the question is whether this save
    /// could be deleting a procedure. <c>gherkin_source</c> is still a term although §255 stopped writing it, because a case authored
    /// before the backfill has its procedure only in the blob.
    /// </summary>
    internal static bool HasProcedure(TestCaseRow row, IReadOnlyList<TestStep> storedSteps) =>
        storedSteps.Count > 0 || !string.IsNullOrWhiteSpace(row.GherkinSource);

    private async Task<CaseWrite> ApplyAsync(
        Guid userId,
        Guid projectId,
        Guid caseId,
        CaseRequest sent,
        PatchBody body,
        long? expectedLockVersion,
        CancellationToken cancellationToken)
    {
        // The second gate, and the one a two-segment path needs: is this case in THAT project.
        if (await CaseRows.TrackedLiveInProjectAsync(db, projectId, caseId, cancellationToken) is not { } row)
        {
            return new CaseWrite.NotFound();
        }

        // Before validating, so a stale editor is told to reload rather than sent to fix fields in a copy it must discard anyway.
        if (expectedLockVersion is { } expected && expected != row.LockVersion)
        {
            return new CaseWrite.Stale();
        }

        var liveSuites = await LiveSuites.OfProjectAsync(db, projectId, cancellationToken);
        var storedSteps = await db.Set<TestStep>().AsNoTracking()
            .Where(step => step.CaseId == row.Id)
            .OrderBy(step => step.Position).ThenBy(step => step.Id)
            .ToListAsync(cancellationToken);

        // The body laid over the case as it stands, and everything below reads the RESULT: a partially overlaid request would check the
        // payload against one case and store another.
        var request = CaseRequest.Overlay(CaseEdit.AsRequest(row, storedSteps), sent, body);

        // One answer to "what does this project offer", checked and then rendered from: two reads would accept a value retired between them
        // and omit it from the response that reports the save.
        var dimensions = await classification.VocabularyAsync(projectId, cancellationToken);
        var vocabulary = ClassificationVocabulary.Of(dimensions);

        var storedPre = await conditions.LiveAttachedIdsOfAsync(row.Id, SuiteCondition.Pre, cancellationToken);
        var storedPost = await conditions.LiveAttachedIdsOfAsync(row.Id, SuiteCondition.Post, cancellationToken);
        var acceptable = new HashSet<Guid>(
            await library.LiveIdsInProjectAsync(projectId, CaseEdit.ReferencedConditionIds(request.Preconditions, request.Postconditions), cancellationToken));
        acceptable.UnionWith(storedPre);
        acceptable.UnionWith(storedPost);

        // Resolved BEFORE validating and reused by the reconcile: a save that also MOVES the case would otherwise resolve the declines against
        // the folder it is going to instead of the one the client was looking at.
        var here = await conditions.ReachingAtAsync(row.SuiteId, liveSuites, cancellationToken);
        var retained = request.SuiteId == row.SuiteId
            ? here.All
            : (await conditions.ReachingAtAsync(request.SuiteId, liveSuites, cancellationToken)).All;

        // Which suites hold this case RIGHT NOW. Two of the three membership arms move on this path, and a suite that LOSES the case by
        // either is unfindable afterwards, so the losers are captured here or they stay pinned to a composition they no longer have.
        var suitesBefore = await suiteVersions.HoldersBeforeAsync([row.Id], cancellationToken);

        var storedAutomationTags = body.Has("automationTags")
            ? await db.Set<CaseAutomationTag>().AsNoTracking().Where(tag => tag.CaseId == row.Id).Select(tag => tag.Tag).ToListAsync(cancellationToken)
            : [];

        var validated = CaseEdit.Validate(
            request,
            new CaseEditContext(
                liveSuites.Select(suite => suite.Id).ToHashSet(),
                storedSteps.Select(step => step.Id).ToHashSet(),
                vocabulary,
                (await classifications.LiveValueIdsOfAsync(row.Id, dimensions, cancellationToken)).ToHashSet(),
                acceptable,
                storedPre,
                storedPost,
                here.Declinable,
                retained,
                await conditions.StoredDeclinedIdsAsync(row.Id, cancellationToken),
                await CaseRows.TakenAmongAsync(db, CaseEdit.TrimToNull(request.AutomationKey), row.Id, cancellationToken),
                row.OwnerId,
                storedAutomationTags,
                // REQUIRED of a case that has a procedure and DEFERRED of a stub: what is still refused is emptying a procedure that exists,
                // and a client fixing a typo in a stub's title is not made to invent one.
                HasProcedure(row, storedSteps) ? CaseEdit.ProcedureRule.Required : CaseEdit.ProcedureRule.Deferred));
        if (validated is CaseEdit.Outcome.Invalid invalid)
        {
            return new CaseWrite.Invalid(invalid.Errors);
        }

        var accepted = (CaseEdit.Outcome.Valid)validated;
        var now = time.GetUtcNow();
        await using var transaction = await WriteTransaction.BeginAsync(db, cancellationToken);

        // §6g's edit-after-approval rule, RE_REVIEW arm. An ordinary edit cannot set the status, so this is the only way a save changes it.
        var unApproves = row.LifecycleStatus == nameof(Http.Contract.LifecycleStatus.APPROVED)
            && await reviews.ReReviewOnEditAsync(projectId, ReviewSubjectType.Case, cancellationToken);

        row.ApplyEdit(accepted.Edit, userId, now);
        if (unApproves)
        {
            // No version row of its own and no bump: the status is not authored content, so the edit's own version is the whole record.
            row.ReturnToDraftWithEdit();
        }

        await content.ReconcileAsync(row.Id, accepted.Edit, accepted.Tags, vocabulary, here, retained, cancellationToken);

        // Decided before the number is stamped and stamped before anything is rendered, so the snapshot and the response are one render.
        var decision = await versions.DecideAsync(row, accepted.Edit, cancellationToken);
        row.AdvanceVersion(decision.VersionNo);

        // Saved here so a constraint this class did not validate fails at its cause, before the version row and the audit row are written on top of it.
        await db.SaveChangesAsync(cancellationToken);

        var view = await renderer.RenderAsync(CompanyId, row, liveSuites, dimensions, cancellationToken);
        versions.Write(row, accepted.Edit, decision, view, userId, now);

        // AFTER the render, unlike the reconciles: those write the case's own rows, so rendering first would report the case as it was on
        // the way in. This writes other aggregates' rows and touches nothing the response carries.
        await suiteVersions.ReconcileAfterCaseWriteAsync(projectId, suitesBefore, [row.Id], userId, now, cancellationToken);

        // An explicit save promotes the buffer into the case and clears it — the SAVER'S OWN, and nobody else's: a colleague's unsaved
        // draft survives and comes back marked stale. Inside this transaction, so a committed save whose buffer survived cannot make the
        // editor offer to restore content the user already saved. Usually deletes nothing.
        await db.Set<TestCaseDraft>().Where(draft => draft.CaseId == row.Id && draft.UserId == userId).ExecuteDeleteAsync(cancellationToken);

        // The version the edit produced and whether it was new, not a diff: the diff belongs to the snapshot. A no-op save is recorded too —
        // "Ana saved this and nothing changed" is what an audit trail is for.
        db.Add(Audit(projectId, userId, AuditAction, row, new JsonObject { ["versionNo"] = decision.VersionNo, ["newVersion"] = decision.IsNew }, now));
        if (unApproves)
        {
            db.Add(Audit(
                projectId, userId, AuditActionReReview, row,
                new JsonObject { ["key"] = row.Key, ["from"] = "APPROVED", ["to"] = "DRAFT", ["reason"] = "EDIT_AFTER_APPROVAL" }, now));
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        RepositoryTelemetry.CasesWritten.Add(1, new KeyValuePair<string, object?>(RepositoryTelemetry.Operation, "update"));
        return new CaseWrite.Updated(view);
    }

    private AuditEventEntity Audit(Guid projectId, Guid userId, string action, TestCaseRow row, JsonObject changes, DateTimeOffset now) =>
        AuditEventEntity.Record(ids.NewId(), CompanyId, projectId, userId, token.Token?.TokenId, action, AuditTarget, [row.Id], changes.ToJsonString(), now);
}

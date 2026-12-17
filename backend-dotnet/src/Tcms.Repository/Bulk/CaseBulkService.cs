using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Project;
using Tcms.Repository.Cases;
using Tcms.Repository.Persistence;
using Tcms.Repository.Suites;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using AuditEventEntity = Tcms.Tenancy.Persistence.AuditEvent;
using ReviewSubjectType = Tcms.Project.ReviewSubjectType;
using SuiteEntity = Tcms.Repository.Persistence.Suite;
using StepRow = Tcms.Repository.Persistence.TestStep;
using TestCaseRow = Tcms.Repository.Persistence.TestCase;

namespace Tcms.Repository.Bulk;

/// <summary>
/// Mass edits over a selection of cases, previewed before they happen (the Java <c>CaseBulkService</c>). A preview and a commit run the same
/// code and differ only in whether <see cref="Mutate"/> is called, so they cannot reach different verdicts. Every requested id lands in exactly one
/// of three buckets; an id the project does not hold is a skip with a reason, never an error and never a drop.
/// </summary>
/// <remarks>
/// <para>
/// The commit is one transaction: every case's change, its version row where the command changes authored content, the suites' compositions, and
/// one audit row naming every changed case. A commit that changes nothing writes no audit row, since it would record something that did not
/// happen. The verdicts are computed from rows read <em>before</em> any is changed, so no case's verdict depends on the order of the selection.
/// </para>
/// <para>
/// A move reads the suites that held the cases BEFORE it mutates and reconciles them after (<see cref="SuiteVersions"/>): a suite that loses a case
/// through a tag or an added arm is unfindable afterwards, and stays pinned to a composition it no longer has.
/// </para>
/// </remarks>
internal sealed class CaseBulkService(
    TcmsDbContext db,
    ProjectScope scope,
    IProjectMemberDirectory members,
    IProjectClassification classification,
    ConditionLibrary library,
    CaseConditions conditions,
    CaseVersions versions,
    CaseRenderer renderer,
    SuiteVersions suiteVersions,
    IReviewLadder reviews,
    ICompanyContext companyContext,
    ITokenContext token,
    TimeProvider time,
    IIdGenerator ids)
{
    private const string AuditTarget = "test_case";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    /// <summary>
    /// Parses first, so a 400 is raised before any row is read and before the gate; then gates on the command's floor; then applies. The wording of
    /// the refusal depends on whether the caller can edit cases at all.
    /// </summary>
    public async Task<BulkOutcome> RunAsync(Guid userId, Guid projectId, BulkOperationBody? request, CancellationToken cancellationToken)
    {
        using var activity = RepositoryTelemetry.Source.StartActivity(RepositoryTelemetry.BulkApplySpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, CompanyId);
        activity?.SetTag(TelemetryAttributes.ProjectId, projectId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        activity?.SetTag(RepositoryTelemetry.BulkAction, request?.Action?.ToString());
        activity?.SetTag(RepositoryTelemetry.DryRun, request?.IsPreview ?? true);
        try
        {
            var outcome = await ParseAndGateAsync(userId, projectId, request, cancellationToken);
            activity?.SetTag(TelemetryAttributes.Outcome, outcome.Name);
            return outcome;
        }
        catch (DbUpdateConcurrencyException)
        {
            // Two saves interleaved; the transaction has rolled back by the time the exception exists.
            activity?.SetTag(TelemetryAttributes.Outcome, "stale");
            return new BulkOutcome.Stale();
        }
        catch (Exception failure)
        {
            activity.Failed(failure);
            throw;
        }
    }

    private async Task<BulkOutcome> ParseAndGateAsync(
        Guid userId, Guid projectId, BulkOperationBody? request, CancellationToken cancellationToken)
    {
        var parsed = BulkOperations.Parse(request);
        if (parsed is BulkOperations.Outcome.Invalid invalid)
        {
            return new BulkOutcome.Invalid(invalid.Errors);
        }

        var valid = (BulkOperations.Outcome.Valid)parsed;

        // Whether this caller may take a row ACROSS the approval edge: asked once, applied to every row by BulkVerdicts.EvaluateStatus.
        var approver = valid.Command is BulkCommand.SetStatus
            && await scope.HoldsAsync(userId, projectId, BulkOperations.ApproveCase, cancellationToken);

        switch (await scope.WriteGateAsync(userId, projectId, valid.Command.Permission, cancellationToken))
        {
            case ProjectScope.Gate.Unreachable:
                return new BulkOutcome.NotFound();
            case ProjectScope.Gate.Denied:
                return new BulkOutcome.Forbidden(BulkOperations.Refusal(
                    valid.Command, await scope.HoldsAsync(userId, projectId, BulkOperations.EditCase, cancellationToken)));
            default:
                return await ApplyAsync(userId, projectId, valid.Command, valid.CaseIds, request!.IsPreview, approver, cancellationToken);
        }
    }

    private async Task<BulkOutcome> ApplyAsync(
        Guid userId,
        Guid projectId,
        BulkCommand command,
        IReadOnlyList<Guid> caseIds,
        bool dryRun,
        bool approver,
        CancellationToken cancellationToken)
    {
        if (await CheckArgumentAsync(projectId, command, cancellationToken) is { } argumentErrors)
        {
            return new BulkOutcome.Invalid(argumentErrors);
        }

        // Tracked: the commit mutates the very rows it read. A project predicate on top of the id list is what keeps a sibling project's case out.
        var wanted = caseIds.ToArray();
        var found = await db.Set<TestCaseRow>()
            .Where(row => row.ProjectId == projectId && row.DeletedAt == null && wanted.Contains(row.Id))
            .ToListAsync(cancellationToken);
        var byId = found.ToDictionary(row => row.Id);
        var context = await LoadContextAsync(userId, projectId, command, found, cancellationToken);
        var now = time.GetUtcNow();

        var changed = new List<string>();
        var unchanged = new List<string>();
        var skipped = new List<Skipped>();
        var changedIds = new List<Guid>();
        var declinesEnded = new List<string>();
        var tally = new Dictionary<string, long>(StringComparer.Ordinal);

        // A preview writes nothing, so it needs no transaction and no pre-image of the suites.
        await using var transaction = dryRun ? null : await db.Database.BeginTransactionAsync(cancellationToken);
        var suitesBefore = dryRun ? new HashSet<Guid>() : await suiteVersions.HoldersBeforeAsync(caseIds, cancellationToken);

        foreach (var caseId in caseIds)
        {
            if (!byId.TryGetValue(caseId, out var row))
            {
                skipped.Add(new Skipped(key: caseId.ToString("D"), reason: BulkVerdicts.NoLongerHere));
                Count(tally, new BulkVerdict.Skipped(BulkVerdicts.NoLongerHere));
                continue;
            }

            var verdict = BulkVerdicts.Evaluate(row, command, context, approver);
            Count(tally, verdict);
            switch (verdict)
            {
                case BulkVerdict.Skipped skip:
                    skipped.Add(new Skipped(key: row.Key, reason: skip.Reason));
                    break;
                case BulkVerdict.Unchanged:
                    unchanged.Add(row.Key);
                    break;
                case BulkVerdict.Changed:
                    if (EndsADecline(row, command, context))
                    {
                        declinesEnded.Add(row.Key);
                    }

                    if (!dryRun)
                    {
                        await MutateAsync(userId, projectId, row, command, context, now, cancellationToken);
                    }

                    changed.Add(row.Key);
                    changedIds.Add(row.Id);
                    break;
                default:
                    throw new InvalidOperationException("Unmapped bulk verdict.");
            }
        }

        Guid? auditEventId = null;
        if (!dryRun && changedIds.Count > 0)
        {
            await suiteVersions.ReconcileAfterCaseWriteAsync(projectId, suitesBefore, changedIds, userId, now, cancellationToken);
            auditEventId = ids.NewId();
            db.Add(AuditEventEntity.Record(
                auditEventId.Value, CompanyId, projectId, userId, token.Token?.TokenId, command.AuditAction, AuditTarget, changedIds,
                command.AuditDetail(changedIds.Count), now));
        }

        if (transaction is not null)
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            Publish(command, tally);
        }

        return new BulkOutcome.Done(new BulkResult(
            auditEventId: auditEventId,
            changed: changed,
            declinesEnded: declinesEnded,
            dryRun: dryRun,
            skipped: skipped,
            total: caseIds.Count,
            unchanged: unchanged));
    }

    private static void Count(Dictionary<string, long> tally, BulkVerdict verdict) =>
        tally[verdict.Name] = tally.GetValueOrDefault(verdict.Name) + 1;

    /// <summary>Counted once the commit has landed: a preview, or a commit that rolled back, wrote nothing.</summary>
    private static void Publish(BulkCommand command, Dictionary<string, long> tally)
    {
        foreach (var (verdict, count) in tally)
        {
            RepositoryTelemetry.BulkItems.Add(
                count,
                new KeyValuePair<string, object?>(RepositoryTelemetry.BulkAction, ActionName(command)),
                new KeyValuePair<string, object?>(RepositoryTelemetry.BulkVerdict, verdict));
        }
    }

    private static string ActionName(BulkCommand command) => command switch
    {
        BulkCommand.SetStatus => nameof(BulkOperationAction.SET_STATUS),
        BulkCommand.SetAutomationStatus => nameof(BulkOperationAction.SET_AUTOMATION_STATUS),
        BulkCommand.SetOwner => nameof(BulkOperationAction.SET_OWNER),
        BulkCommand.MoveToSuite => nameof(BulkOperationAction.MOVE_TO_SUITE),
        BulkCommand.AddTags => nameof(BulkOperationAction.ADD_TAGS),
        BulkCommand.AttachCondition => nameof(BulkOperationAction.ATTACH_CONDITIONS),
        BulkCommand.DetachCondition => nameof(BulkOperationAction.DETACH_CONDITIONS),
        _ => throw new InvalidOperationException($"{command.GetType().Name} has no action name."),
    };

    /// <summary>
    /// A move that drops declines the destination does not impose. Reported on the preview too, which is the point: the consequence is disclosed
    /// before the person consents to the move and not apologised for after.
    /// </summary>
    private static bool EndsADecline(TestCaseRow row, BulkCommand command, BulkContext context) =>
        command is BulkCommand.MoveToSuite && context.RetainedDeclinesOf(row.Id).Count != context.DeclinedIdsOf(row.Id).Count;

    /// <summary>
    /// What the argument must be true of the project, checked once for the whole selection and refused as a field error: a suite, an owner or a
    /// condition from another project would otherwise be stapled onto up to five hundred cases. Null when it holds.
    /// </summary>
    private async Task<IReadOnlyDictionary<string, IReadOnlyList<string>>?> CheckArgumentAsync(
        Guid projectId, BulkCommand command, CancellationToken cancellationToken)
    {
        switch (command)
        {
            case BulkCommand.MoveToSuite move:
                return (await LiveSuites.OfProjectAsync(db, projectId, cancellationToken)).Any(suite => suite.Id == move.SuiteId)
                    ? null
                    : Refused("suiteId", "That suite is not in this project.");

            // A member through a team, or a Company Admin, is a member: the directory's answer, never a query over direct grants alone.
            case BulkCommand.SetOwner { OwnerId: { } ownerId }:
                return (await members.MembersOfAsync(projectId, cancellationToken)).Any(person => person.Id == ownerId)
                    ? null
                    : Refused("ownerId", "That person is not a member of this project.");

            case BulkCommand.AttachCondition attach:
                return await ConditionInProjectAsync(projectId, attach.ConditionId, cancellationToken);
            case BulkCommand.DetachCondition detach:
                return await ConditionInProjectAsync(projectId, detach.ConditionId, cancellationToken);

            case BulkCommand.SetOwner:
            case BulkCommand.SetStatus:
            case BulkCommand.SetAutomationStatus:
            case BulkCommand.AddTags:
                return null;

            default:
                throw new InvalidOperationException($"{command.GetType().Name} has no argument check.");
        }
    }

    private async Task<IReadOnlyDictionary<string, IReadOnlyList<string>>?> ConditionInProjectAsync(
        Guid projectId, Guid conditionId, CancellationToken cancellationToken) =>
        (await library.LiveIdsInProjectAsync(projectId, [conditionId], cancellationToken)).Contains(conditionId)
            ? null
            : Refused("conditionId", "That condition is not in this project's library.");

    private static Dictionary<string, IReadOnlyList<string>> Refused(string field, string message) =>
        new(StringComparer.Ordinal) { [field] = [message] };

    private async Task MutateAsync(
        Guid userId, Guid projectId, TestCaseRow row, BulkCommand command, BulkContext context, DateTimeOffset now, CancellationToken cancellationToken)
    {
        switch (command)
        {
            case BulkCommand.SetStatus status:
                row.MoveToStatus(status.Target.ToString(), userId, now);
                await reviews.MovedAsync(
                    projectId, ReviewSubjectType.Case, row.Id, row.CurrentVersionNo, LifecycleLadder.StandingOf(status.Target), userId, now, cancellationToken);
                break;

            case BulkCommand.SetAutomationStatus automation:
                row.ApplyAutomationStatus(automation.Target.ToString(), automation.NotAutomatableReason, userId, now);
                break;

            case BulkCommand.SetOwner owner:
                row.AssignOwner(owner.OwnerId, userId, now);
                break;

            case BulkCommand.MoveToSuite move:
                row.MoveToSuite(move.SuiteId, userId, now);

                // A decline is a decision about a rule the case's folder imposes. After a move, the ones the destination does not impose are
                // about nothing: dropped, and the case's hash is taken without them so moving away and back does not resurrect them.
                if (context.DeclinedIdsOf(row.Id).Count > 0)
                {
                    var surviving = context.RetainedDeclinesOf(row.Id);
                    await conditions.ReconcileOptoutsAsync(row.Id, new HashSet<Guid>(), context.RetainedAtTarget, surviving, cancellationToken);
                    context.Declines[row.Id] = [.. surviving];
                }

                break;

            case BulkCommand.AddTags add:
                var existing = context.Tags.GetValueOrDefault(row.Id) ?? [];
                db.AddRange(add.Tags.Where(tag => !existing.Contains(tag)).Select(tag => CaseTag.Of(CompanyId, row.Id, tag)));
                break;

            case BulkCommand.AttachCondition attach:
                var next = context.ConditionsOf(row.Id).Where(held => held.Kind == attach.Kind).Select(held => held.Position).DefaultIfEmpty(-1).Max() + 1;
                db.Add(CaseCondition.Of(ids.NewId(), CompanyId, row.Id, attach.ConditionId, attach.Kind, next));
                break;

            case BulkCommand.DetachCondition detach:
                db.RemoveRange(context.ConditionsOf(row.Id).Where(held => held.ConditionId == detach.ConditionId));
                break;

            default:
                throw new InvalidOperationException($"{command.GetType().Name} has no mutation.");
        }

        if (command.ChangesAuthoredContent)
        {
            await WriteVersionAsync(userId, row, context, now, cancellationToken);
        }
    }

    /// <summary>
    /// The version row for a change to authored content. The edit is rebuilt from the row AFTER the mutation, through the same normalizer the
    /// ordinary save uses, so a no-op save that follows a bulk move produces the same hash and writes nothing.
    /// </summary>
    private async Task WriteVersionAsync(Guid userId, TestCaseRow row, BulkContext context, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var steps = await StepsOfAsync(row.Id, cancellationToken);
        var edit = CaseEdit.Of(
            row,
            steps,
            context.LiveSuiteIds,
            context.ClassificationOf(row.Id),
            context.ConditionIdsOf(row.Id, SuiteCondition.Pre),
            context.ConditionIdsOf(row.Id, SuiteCondition.Post),
            context.DeclinedIdsOf(row.Id),
            await CaseRows.TakenAmongAsync(db, CaseEdit.TrimToNull(row.AutomationKey), row.Id, cancellationToken))
            ?? throw new InvalidOperationException($"A case passed the reconstructable check and then failed to reconstruct: {row.Id}");

        var decision = await versions.DecideAsync(row, edit, cancellationToken);
        row.AdvanceVersion(decision.VersionNo);

        // Saved before the render: the renderer reads the database, and the move, the declines and the version number must be in it.
        await db.SaveChangesAsync(cancellationToken);
        var view = await renderer.RenderAsync(CompanyId, row, context.LiveSuites, context.Vocabularies, cancellationToken);
        versions.Write(row, edit, decision, view, userId, now);
    }

    private async Task<IReadOnlyList<StepRow>> StepsOfAsync(Guid caseId, CancellationToken cancellationToken) =>
        await db.Set<StepRow>().AsNoTracking()
            .Where(step => step.CaseId == caseId)
            .OrderBy(step => step.Position).ThenBy(step => step.Id)
            .ToListAsync(cancellationToken);

    /// <summary>Reads what the command needs about the selection, once. Only what the command asks for: most actions load one collection or none.</summary>
    private async Task<BulkContext> LoadContextAsync(
        Guid userId, Guid projectId, BulkCommand command, IReadOnlyList<TestCaseRow> found, CancellationToken cancellationToken)
    {
        var authored = command.ChangesAuthoredContent;
        var caseIds = found.Select(row => row.Id).ToArray();
        var liveSuites = authored ? await LiveSuites.OfProjectAsync(db, projectId, cancellationToken) : [];
        var liveSuiteIds = liveSuites.Select(suite => suite.Id).ToHashSet();

        var tags = new Dictionary<Guid, HashSet<string>>();
        if (command is BulkCommand.AddTags && caseIds.Length > 0)
        {
            foreach (var tag in await db.Set<CaseTag>().AsNoTracking().Where(row => caseIds.Contains(row.CaseId)).ToListAsync(cancellationToken))
            {
                if (!tags.TryGetValue(tag.CaseId, out var set))
                {
                    tags[tag.CaseId] = set = new HashSet<string>(StringComparer.Ordinal);
                }

                set.Add(tag.Tag);
            }
        }

        // Tracked: a detach removes these very rows, and an attach reads their positions.
        var attachments = new Dictionary<Guid, List<CaseCondition>>();
        if ((command is BulkCommand.AttachCondition or BulkCommand.DetachCondition || authored) && caseIds.Length > 0)
        {
            var rows = await db.Set<CaseCondition>().Where(row => caseIds.Contains(row.CaseId))
                .OrderBy(row => row.Kind).ThenBy(row => row.Position).ThenBy(row => row.Id)
                .ToListAsync(cancellationToken);
            foreach (var row in rows)
            {
                if (!attachments.TryGetValue(row.CaseId, out var list))
                {
                    attachments[row.CaseId] = list = [];
                }

                list.Add(row);
            }
        }

        var declines = new Dictionary<Guid, List<Guid>>();
        if (authored && caseIds.Length > 0)
        {
            foreach (var optout in await db.Set<CaseConditionOptout>().AsNoTracking().Where(row => caseIds.Contains(row.CaseId)).ToListAsync(cancellationToken))
            {
                if (!declines.TryGetValue(optout.CaseId, out var list))
                {
                    declines[optout.CaseId] = list = [];
                }

                list.Add(optout.SuiteConditionId);
            }
        }

        // The destination is one suite for the whole batch, so what still reaches it is resolved once.
        var retainedAtTarget = command is BulkCommand.MoveToSuite move && caseIds.Length > 0
            ? (await conditions.ReachingAtAsync(move.SuiteId, liveSuites, cancellationToken)).All
            : new HashSet<Guid>();

        var vocabularies = authored ? await classification.VocabularyAsync(projectId, cancellationToken) : [];
        var classifications = new Dictionary<Guid, IReadOnlySet<Guid>>();
        if (authored && caseIds.Length > 0)
        {
            var offered = ClassificationVocabulary.Of(vocabularies).LiveValueIds;
            foreach (var group in (await db.Set<CaseClassification>().AsNoTracking().Where(row => caseIds.Contains(row.CaseId)).ToListAsync(cancellationToken))
                .Where(row => offered.Contains(row.ValueId)).GroupBy(row => row.CaseId))
            {
                classifications[group.Key] = group.Select(row => row.ValueId).ToHashSet();
            }
        }

        var priorEdits = new Dictionary<Guid, CaseEdit>();
        if (authored)
        {
            foreach (var row in found)
            {
                var prior = CaseEdit.Of(
                    row,
                    await StepsOfAsync(row.Id, cancellationToken),
                    liveSuiteIds,
                    classifications.GetValueOrDefault(row.Id) ?? new HashSet<Guid>(),
                    attachments.GetValueOrDefault(row.Id)?.Where(held => held.Kind == SuiteCondition.Pre && held.ConditionId is not null).Select(held => held.ConditionId!.Value).ToList() ?? [],
                    attachments.GetValueOrDefault(row.Id)?.Where(held => held.Kind == SuiteCondition.Post && held.ConditionId is not null).Select(held => held.ConditionId!.Value).ToList() ?? [],
                    declines.GetValueOrDefault(row.Id) ?? [],
                    await CaseRows.TakenAmongAsync(db, CaseEdit.TrimToNull(row.AutomationKey), row.Id, cancellationToken));
                if (prior is not null)
                {
                    priorEdits[row.Id] = prior;
                }
            }
        }

        // Only an approval can be refused by the review policy, and only when there is something to refuse.
        var reviewRefusals = command is BulkCommand.SetStatus { Target: LifecycleStatus.APPROVED } && caseIds.Length > 0
            ? await reviews.RefusesEachAsync(projectId, ReviewSubjectType.Case, caseIds, userId, cancellationToken)
            : new Dictionary<Guid, string>();

        return new BulkContext(
            liveSuites, liveSuiteIds, vocabularies, tags, attachments, declines, retainedAtTarget, classifications, priorEdits, reviewRefusals);
    }
}

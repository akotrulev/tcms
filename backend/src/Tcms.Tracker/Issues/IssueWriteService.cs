using System.Diagnostics;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Identity;
using Tcms.Project;
using Tcms.Storage;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Attachments;
using Tcms.Tracker.Releases;
using Tcms.Tracker.Releases.Packs;
using Tcms.Tracker.Sorting;
using Tcms.Tracker.Workflow;
using AuditEventEntity = Tcms.Tenancy.Persistence.AuditEvent;
using IssueRow = Tcms.Tracker.Persistence.Issue;
using ProjectEntity = Tcms.Project.Persistence.Project;

namespace Tcms.Tracker.Issues;

/// <summary>
/// The writes of the Java <c>IssueService</c>: create, field edit and soft delete. The move is not here: status has one writer,
/// the transition. The gate runs before the payload is looked at, so a caller who may not write cannot probe which keys exist.
/// </summary>
internal sealed class IssueWriteService(
    TcmsDbContext db,
    ProjectScope scope,
    IssueViews views,
    IssueFiles files,
    TransitionService transitions,
    PackWriteRequests packs,
    IProjectKeys keys,
    IProjectAccess access,
    IProjectClassification classification,
    ICompanyMembershipRepository memberships,
    IOutbox outbox,
    ICompanyContext companyContext,
    ITokenContext token,
    TimeProvider time,
    IIdGenerator ids) : IIssueWriteService
{
    private const string WriteIssue = "issue:write";
    private const string Contribute = "project:contribute";
    public const string StatusNotAllowedType = "status-not-allowed";

    private const string StatusNotAllowedDetail =
        "A new issue cannot be created already finished. Create it in an earlier status and move it on.";

    private const string IdempotencyIndex = "issue_created_idempotency_key_idx";
    private const int MaxPrUrl = 2000;

    /// <summary>The longest <c>Idempotency-Key</c> stored, the contract's <c>maxLength</c>.</summary>
    public const int MaxIdempotencyKey = 200;

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public async Task<IssueWrite> CreateAsync(
        Guid userId, IssueBody body, string? idempotencyKey, CancellationToken cancellationToken)
    {
        // No project means no gate to run, and the caller is told which field is missing rather than given a 404.
        if (body.ProjectId is not { } projectId)
        {
            return new IssueWrite.Invalid(FieldErrors.One("projectId", "Choose a project."));
        }

        return await TracedAsync(TrackerTelemetry.IssueCreateSpan, userId, async activity =>
        {
            activity?.SetTag(TelemetryAttributes.ProjectId, projectId);
            return await scope.GateAsync(userId, projectId, WriteIssue, cancellationToken) switch
            {
                TrackerGate<ProjectEntity>.Allowed allowed =>
                    await ValidateAndCreateAsync(userId, allowed.Value, body, idempotencyKey, cancellationToken),
                TrackerGate<ProjectEntity>.Denied => new IssueWrite.Forbidden(),
                _ => new IssueWrite.NotFound(),
            };
        });
    }

    public Task<IssueWrite> UpdateAsync(
        Guid userId, string key, IssueUpdateBody request, PatchBody patch, CancellationToken cancellationToken) =>
        TracedAsync(TrackerTelemetry.IssueUpdateSpan, userId, activity =>
            OnIssueAsync(userId, key, WriteIssue, activity, (project, issue) =>
                ApplyUpdateAsync(userId, project, issue, request, patch, cancellationToken), cancellationToken));

    /// <summary>
    /// Confirms every suggested value of one issue. Signed-in people only: any token is refused. With nothing suggested the
    /// issue is answered as it is and no history is written.
    /// </summary>
    public Task<IssueWrite> ConfirmSortingAsync(Guid userId, string key, CancellationToken cancellationToken) =>
        TracedAsync(TrackerTelemetry.SortingConfirmSpan, userId, activity =>
            OnIssueAsync(userId, key, WriteIssue, activity, async (project, issue) =>
            {
                if (!SortingMarks.ByPerson(userId, token.Token))
                {
                    return new IssueWrite.Forbidden();
                }

                var vocabulary = await VocabularyAsync(project.Id, cancellationToken);
                var suggested = SortingMarks.Suggested(SortingState.Of(issue), vocabulary);
                var now = time.GetUtcNow();
                if (issue.ConfirmSorting(suggested, userId, now))
                {
                    var fields = new JsonArray([.. suggested.Select(field => JsonValue.Create(field.ToString()))]);
                    Audit(
                        project, userId, issue, "issue.sorting_confirmed",
                        new JsonObject { ["key"] = issue.IssueKey, ["fields"] = fields }, now);
                    if (!await SavedAsync(cancellationToken))
                    {
                        return new IssueWrite.Stale();
                    }
                }

                return new IssueWrite.Updated(await views.ViewOfAsync(userId, issue, project, cancellationToken));
            }, cancellationToken));

    /// <summary>Soft delete, refused while anything hangs off the issue: the choice between a cascade and orphans is not made here.</summary>
    public Task<IssueWrite> DeleteAsync(Guid userId, string key, CancellationToken cancellationToken) =>
        OnIssueAsync(userId, key, Contribute, null, async (project, issue) =>
        {
            await using var transaction = await WriteTransaction.BeginAsync(db, cancellationToken);
            if (!await db.HoldMembershipOfAsync(issue, null, cancellationToken))
            {
                return new IssueWrite.NotFound();
            }

            var release = await db.ReleaseSlotAsync(issue.ReleaseId, cancellationToken);
            if (IssueReleaseRules.DeleteRefusal(release) is { } frozen)
            {
                return new IssueWrite.Refused(frozen.Type, frozen.Detail);
            }

            var children = await db.LiveIssues().CountAsync(child => child.ParentId == issue.Id, cancellationToken);
            if (children > 0)
            {
                return new IssueWrite.HasChildren(children);
            }

            var bytes = await files.RemoveAllAsync(userId, issue, cancellationToken);
            var now = time.GetUtcNow();
            issue.SoftDelete(userId, now);
            await AuditAsync(project, userId, issue, "issue.deleted", now, cancellationToken);
            if (!await SavedAsync(cancellationToken))
            {
                return new IssueWrite.Stale();
            }

            await transaction.CommitAsync(cancellationToken);
            TrackerTelemetry.FilesRemovedBy(TrackerTelemetry.IssueDeletedReason, bytes.Count);
            files.DeleteBytes(bytes);
            return new IssueWrite.Deleted();
        }, cancellationToken);

    /// <summary>The key names no project, so the issue is read first and its own project is what the permission is asked of.</summary>
    private async Task<IssueWrite> OnIssueAsync(
        Guid userId,
        string key,
        string permission,
        Activity? activity,
        Func<ProjectEntity, IssueRow, Task<IssueWrite>> write,
        CancellationToken cancellationToken)
    {
        if (await db.LiveIssues().SingleOrDefaultAsync(issue => issue.IssueKey == key, cancellationToken) is not { } issue)
        {
            return new IssueWrite.NotFound();
        }

        activity?.SetTag(TelemetryAttributes.ProjectId, issue.ProjectId);
        return await scope.GateAsync(userId, issue.ProjectId, permission, cancellationToken) switch
        {
            TrackerGate<ProjectEntity>.Allowed allowed => await write(allowed.Value, issue),
            TrackerGate<ProjectEntity>.Denied => new IssueWrite.Forbidden(),
            _ => new IssueWrite.NotFound(),
        };
    }

    private async Task<IssueWrite> ValidateAndCreateAsync(
        Guid userId, ProjectEntity project, IssueBody body, string? idempotencyKey, CancellationToken cancellationToken)
    {
        var intent = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey;
        if (intent?.Length > MaxIdempotencyKey)
        {
            return new IssueWrite.Invalid(
                FieldErrors.One("Idempotency-Key", $"Send a key of at most {MaxIdempotencyKey} characters."));
        }

        // Before a number is allocated, so a retry of one intent burns none.
        if (await ReplayAsync(userId, project, intent, cancellationToken) is { } replay)
        {
            return replay;
        }

        var catalogue = await IssueCatalogue.LoadAsync(db, [project.Id], cancellationToken);
        var parent = await ParentOfAsync(body.ParentKey, project.Id, cancellationToken);
        var type = catalogue.TypeRow(body.TypeId);
        var validated = IssueEdit.ValidateCreate(body, type, catalogue.TypeRow(parent?.TypeId), ids);
        if (validated is IssueEdit.Outcome.Invalid invalid)
        {
            return new IssueWrite.Invalid(invalid.Errors);
        }

        var edit = ((IssueEdit.Outcome.Valid)validated).Edit;
        if (await ReferenceErrorsAsync(edit, project.Id, cancellationToken) is { } errors)
        {
            return new IssueWrite.Invalid(errors);
        }

        var sorting = SortingWrite.OfCreate(body);
        var vocabulary = await VocabularyNamedByAsync(sorting, project.Id, cancellationToken);
        if (sorting.Errors(vocabulary) is { } sortingErrors)
        {
            return new IssueWrite.Invalid(sortingErrors);
        }

        var start = StartOf(catalogue, type!, body.StatusId, project.Id);
        if (start is null)
        {
            return new IssueWrite.Invalid(FieldErrors.One("statusId", "Choose one of this project's own statuses."));
        }

        if (IssueCatalogue.KindOf(start) == IssueStatusKind.DONE)
        {
            return new IssueWrite.Refused(StatusNotAllowedType, StatusNotAllowedDetail);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        IssueInsert inserted;
        try
        {
            inserted = await InsertAsync(
                project, userId, new NewIssue(body, edit, type!, start.Id, parent?.Id, intent), cancellationToken);
        }
        catch (DbUpdateException race) when (race.InnerException is PostgresException { ConstraintName: IdempotencyIndex })
        {
            // Two requests of one intent raced past the read: the loser answers with the winner's issue.
            await transaction.RollbackAsync(cancellationToken);
            db.ChangeTracker.Clear();
            return await ReplayAsync(userId, project, intent, cancellationToken)
                ?? throw new InvalidOperationException("The idempotency key collided and its issue is not readable.");
        }

        if (inserted.Refusal is { } refusal)
        {
            return refusal;
        }

        var view = await views.ViewOfAsync(userId, inserted.Row!, project, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        CountCreated(type!.Level, inserted.SortRequested);
        return new IssueWrite.Created(view);
    }

    /// <summary>
    /// Writes one validated issue into the transaction the caller holds: its number, row, history, sorting and assignment events
    /// and attachment claim, saved and not committed (plan 048 D7). A refusal writes nothing. The caller commits, and then
    /// counts it with <see cref="CountCreated"/>.
    /// </summary>
    internal async Task<IssueInsert> InsertAsync(
        ProjectEntity project, Guid userId, NewIssue issue, CancellationToken cancellationToken)
    {
        var (body, edit, type) = (issue.Body, issue.Edit, issue.Type);
        var now = time.GetUtcNow();
        var stack = body.StackId is { } stackId ? StackChoice.Set(stackId) : StackChoice.Unsaid;
        var placed = await DecidePlacementAsync(
            project.Id, type.Level == IssueLevel.EPIC, IssuePlacement.None, stack, body.Release, cancellationToken);
        if (placed.Refusal is { } refusal)
        {
            return new IssueInsert(refusal, null, false);
        }

        var allocated = await keys.AllocateAsync(project.Id, 1, cancellationToken);
        var created = IssueRow.Create(
            ids.NewId(), CompanyId, project.Id, allocated.KeyAt(0), allocated.SeqAt(0), type.Id, issue.StatusId, issue.ParentId,
            edit, placed.Placement, body.AgentEligible == true, userId, issue.Intent, now);
        var byPerson = SortingMarks.ByPerson(userId, token.Token);
        created.WriteSorting(SortingWrite.OfCreate(body), byPerson);
        created.MarkMustTest(body.MustTest == true);
        if (body.StackId is not null)
        {
            created.MarkStack(byPerson);
        }

        var requested = SortRequest.Mark(
            created, await db.ReleaseSlotAsync(created.ReleaseId, cancellationToken), now, outbox);
        db.Add(created);
        await AuditAsync(project, userId, created, "issue.created", now, cancellationToken);
        AuditPlacement(project, userId, created, IssuePlacement.None, placed, now);
        AnnounceAssignment(created, previousAssignee: null);
        await db.SaveChangesAsync(cancellationToken);
        await files.ClaimNamedAsync(
            userId, project.Id, created.Description, AttachmentOwner.Issue, created.Id, cancellationToken);
        return new IssueInsert(null, created, requested);
    }

    /// <summary>The metrics of an issue that was inserted, once its transaction has committed.</summary>
    internal static void CountCreated(IssueLevel level, bool sortRequested)
    {
        SortRequest.Count(sortRequested ? 1 : 0);
        TrackerTelemetry.IssuesCreated.Add(
            1, new KeyValuePair<string, object?>(TrackerTelemetry.LevelTag, level.ToString().ToLowerInvariant()));
    }

    private async Task<SortingVocabulary> VocabularyAsync(Guid projectId, CancellationToken cancellationToken) =>
        SortingVocabulary.Of(await classification.VocabularyAsync(projectId, cancellationToken));

    private async Task<SortingVocabulary> VocabularyNamedByAsync(
        SortingWrite write, Guid projectId, CancellationToken cancellationToken) =>
        write.NamesAValue ? await VocabularyAsync(projectId, cancellationToken) : SortingVocabulary.None;

    /// <summary>The status a new issue starts in: the one asked for, else the type's start by role and position. Null when the id is not the project's.</summary>
    internal static Persistence.IssueStatus? StartOf(IssueCatalogue catalogue, IssueTypeRow type, Guid? statusId, Guid projectId)
    {
        if (statusId is { } asked)
        {
            return catalogue.Statuses.GetValueOrDefault(asked);
        }

        return catalogue.Start(type.Id) ?? throw new InvalidOperationException(
            $"Project {projectId} has no status for a new {type.Name} to start in. Statuses holding the TO_DO role and a first "
            + "position are made by tcms_seed_project_defaults and V22, and a role cannot be removed.");
    }

    private async Task<IssueWrite?> ReplayAsync(
        Guid userId, ProjectEntity project, string? intent, CancellationToken cancellationToken) =>
        intent is not null && await db.ReplayAsync(project.Id, intent, cancellationToken) is { } already
            ? new IssueWrite.Replayed(await views.ViewOfAsync(userId, already, project, cancellationToken))
            : null;

    private async Task<IssueWrite> ApplyUpdateAsync(
        Guid userId,
        ProjectEntity project,
        IssueRow issue,
        IssueUpdateBody request,
        PatchBody patch,
        CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var unmarkingWithAToken = patch.Has("mustTest") && request.MustTest != true && token.Token is not null;
        if ((patch.Has("stackId") || request.Release is not null || unmarkingWithAToken)
            && !await db.HoldMembershipOfAsync(issue, request.StackId, cancellationToken))
        {
            return new IssueWrite.NotFound();
        }

        if (unmarkingWithAToken && issue.MustTest
            && await db.ReleaseSlotAsync(issue.ReleaseId, cancellationToken) is { Status: ReleaseStatus.CUT })
        {
            return new IssueWrite.PersonRequired();
        }

        var catalogue = await IssueCatalogue.LoadAsync(db, [project.Id], cancellationToken);
        var parentKey = patch.Has("parentKey") ? request.ParentKey : await KeyOfParentAsync(issue, cancellationToken);
        var parent = await ParentOfAsync(parentKey, project.Id, cancellationToken);
        if (parent?.Id == issue.Id)
        {
            // ck_issue_not_own_parent would answer this as a 500.
            return new IssueWrite.Invalid(FieldErrors.One("parentKey", "An issue cannot be its own parent."));
        }

        var validated = IssueEdit.ValidateUpdate(
            IssuePatch.Merge(issue, request, patch, ids), catalogue.TypeRow(issue.TypeId)!, parentKey, catalogue.TypeRow(parent?.TypeId));
        if (validated is IssueEdit.Outcome.Invalid invalid)
        {
            return new IssueWrite.Invalid(invalid.Errors);
        }

        var edit = ((IssueEdit.Outcome.Valid)validated).Edit;
        if (await ReferenceErrorsAsync(edit, project.Id, cancellationToken) is { } errors)
        {
            return new IssueWrite.Invalid(errors);
        }

        var prUrl = IssuePatch.PrUrl(issue, request, patch);
        if (prUrl?.Length > MaxPrUrl)
        {
            return new IssueWrite.Invalid(
                FieldErrors.One("prUrl", $"Keep the pull request link to {MaxPrUrl} characters or fewer."));
        }

        var sorting = SortingWrite.OfPatch(request, patch);
        var vocabulary = sorting.AreaSent || sorting.AudienceSent
            ? await VocabularyAsync(project.Id, cancellationToken)
            : SortingVocabulary.None;
        if (sorting.Errors(vocabulary) is { } sortingErrors)
        {
            return new IssueWrite.Invalid(sortingErrors);
        }

        var agentEligible = patch.Has("agentEligible") ? request.AgentEligible == true : issue.AgentEligible;
        var before = IssuePlacement.Of(issue);
        var stack = patch.Has("stackId") ? (request.StackId is { } stackId ? StackChoice.Set(stackId) : StackChoice.Clear) : StackChoice.Unsaid;
        var placed = await DecidePlacementAsync(
            project.Id, catalogue.TypeRow(issue.TypeId)!.Level == IssueLevel.EPIC, before, stack, request.Release, cancellationToken);
        if (placed.Refusal is { } refusal)
        {
            return refusal;
        }

        var now = time.GetUtcNow();
        var wasAssignedTo = issue.AssigneeId;
        var prUrlChanged = !string.Equals(prUrl, issue.PrUrl, StringComparison.Ordinal);
        var eligibilityChanged = agentEligible != issue.AgentEligible;
        var mustTest = patch.Has("mustTest") ? request.MustTest == true : issue.MustTest;
        var mustTestChanged = mustTest != issue.MustTest;
        var marked = SortingState.Of(issue);
        var sortedText = SortedText.Of(issue);
        var areaBefore = issue.AreaId;
        issue.ApplyEdit(edit, placed.Placement, parent?.Id, prUrl, agentEligible, userId, now);
        var byPerson = SortingMarks.ByPerson(userId, token.Token);
        issue.WriteSorting(sorting, byPerson);
        issue.MarkMustTest(mustTest);
        if (patch.Has("stackId"))
        {
            issue.MarkStack(byPerson);
        }

        var requested = sortedText != SortedText.Of(issue)
            && SortRequest.Mark(issue, await db.ReleaseSlotAsync(issue.ReleaseId, cancellationToken), now, outbox);
        await outbox.RecordCoalescedAsync(OutboxEvents.IssuesChanged, cancellationToken);
        var changes = new JsonObject { ["key"] = issue.IssueKey, ["title"] = issue.Title };
        SortingMarks.Record(changes, marked, SortingState.Of(issue), vocabulary);
        Audit(project, userId, issue, "issue.updated", changes, now);
        AuditPlacement(project, userId, issue, before, placed, now);
        if (prUrlChanged)
        {
            // Beside issue.updated: "attached a PR" is an act a reader filters for.
            Audit(project, userId, issue, "issue.pr_url_set", new JsonObject { ["key"] = issue.IssueKey, ["prUrl"] = prUrl }, now);
        }

        if (eligibilityChanged)
        {
            Audit(
                project, userId, issue, "issue.agent_eligibility_set",
                new JsonObject { ["key"] = issue.IssueKey, ["agentEligible"] = agentEligible }, now);
        }

        if (mustTestChanged)
        {
            Audit(
                project, userId, issue, "issue.must_test_changed",
                new JsonObject { ["key"] = issue.IssueKey, ["mustTest"] = mustTest }, now);
        }

        AnnounceAssignment(issue, wasAssignedTo);
        if (!await SavedAsync(cancellationToken))
        {
            return new IssueWrite.Stale();
        }

        if (issue.AreaId != areaBefore)
        {
            await packs.AreaChangedAsync([issue], cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
        }

        if (patch.Has("description"))
        {
            await files.ClaimNamedAsync(
                userId, project.Id, issue.Description, AttachmentOwner.Issue, issue.Id, cancellationToken);
        }

        var view = await views.ViewOfAsync(userId, issue, project, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        CountPlacement(before, placed.Placement);
        SortRequest.Count(requested ? 1 : 0);
        return new IssueWrite.Updated(view);
    }

    /// <summary>
    /// Moves the work into the stack's open release, targeting it first when the issue has none, and into the <c>DONE</c>-role
    /// status when it is not there, by the mover under its own rules and close guard. Already in: unchanged.
    /// </summary>
    public Task<IssueWrite> IncludeAsync(Guid userId, string key, CancellationToken cancellationToken) =>
        TracedAsync(TrackerTelemetry.IssueIncludeSpan, userId, activity =>
            OnIssueAsync(userId, key, WriteIssue, activity, (project, issue) => MoveWorkAsync(
                userId, project, issue, IssueStatusRole.DONE,
                async (current, release, isEpic) =>
                {
                    var stack = current.StackId is { } stackId && current.ReleaseId is null
                        ? await db.StackFactsAsync(project.Id, stackId, holding: true, cancellationToken)
                        : null;
                    return IssueReleaseRules.Include(isEpic, current, release, stack);
                },
                cancellationToken), cancellationToken));

    /// <summary>
    /// Takes the work out of the release and keeps the target; work in the <c>DONE</c>-role status goes back to the
    /// <c>WORKING</c>-role one. Not in the release: unchanged.
    /// </summary>
    public Task<IssueWrite> ExcludeAsync(Guid userId, string key, CancellationToken cancellationToken) =>
        TracedAsync(TrackerTelemetry.IssueExcludeSpan, userId, activity =>
            OnIssueAsync(userId, key, WriteIssue, activity, (project, issue) => MoveWorkAsync(
                userId, project, issue, IssueStatusRole.WORKING,
                (current, release, _) => Task.FromResult(IssueReleaseRules.Exclude(current, release)),
                cancellationToken), cancellationToken));

    /// <summary>
    /// The decision is taken first and refuses without writing. Then the status moves when it must (include: not yet in the
    /// <c>DONE</c> role; exclude: in it), through the mover, which applies the release effect and joins this transaction. Last, the
    /// placement is decided again over what the mover left, so work already in the right status is stamped here.
    /// </summary>
    private async Task<IssueWrite> MoveWorkAsync(
        Guid userId,
        ProjectEntity project,
        IssueRow issue,
        IssueStatusRole into,
        Func<IssuePlacement, ReleaseSlot?, bool, Task<PlacementDecision>> decide,
        CancellationToken cancellationToken)
    {
        var catalogue = await IssueCatalogue.LoadAsync(db, [project.Id], cancellationToken);
        await using var transaction = await WriteTransaction.BeginAsync(db, cancellationToken);
        if (!await db.HoldMembershipOfAsync(issue, null, cancellationToken))
        {
            return new IssueWrite.NotFound();
        }

        var isEpic = catalogue.TypeRow(issue.TypeId)!.Level == IssueLevel.EPIC;
        var first = IssuePlacement.Of(issue);
        var decision = await decide(first, await db.ReleaseSlotAsync(first.ReleaseId, cancellationToken), isEpic);
        if (decision is PlacementDecision.Refused refused)
        {
            return new IssueWrite.Refused(refused.Type, refused.Detail);
        }

        if (await MoveStatusAsync(userId, project, issue, catalogue, into, cancellationToken) is { } notMoved)
        {
            if (notMoved.Refusal is TransitionOutcome.CloseRefused)
            {
                await transaction.CommitAsync(cancellationToken);
            }

            return notMoved;
        }

        var before = IssuePlacement.Of(issue);
        decision = await decide(before, await db.ReleaseSlotAsync(before.ReleaseId, cancellationToken), isEpic);
        var next = ((PlacementDecision.Placed)decision).Next;
        if (next != before)
        {
            var now = time.GetUtcNow();
            issue.Place(next, userId, now);
            await outbox.RecordCoalescedAsync(OutboxEvents.IssuesChanged, cancellationToken);
            AuditPlacement(project, userId, issue, before, new PlacementResult(null, next, null), now);
            if (!await SavedAsync(cancellationToken))
            {
                return new IssueWrite.Stale();
            }
        }

        var view = await views.ViewOfAsync(userId, issue, project, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        PlacementHistory.Count(before, next);
        return new IssueWrite.Updated(view);
    }

    /// <summary>
    /// Null when the status is where the placement wants it or has moved there; else the refusal. Include moves work that is not
    /// in the <c>DONE</c> role; exclude moves work that is.
    /// </summary>
    private async Task<IssueWrite.NotMoved?> MoveStatusAsync(
        Guid userId,
        ProjectEntity project,
        IssueRow issue,
        IssueCatalogue catalogue,
        IssueStatusRole into,
        CancellationToken cancellationToken)
    {
        var inDone = IssueCatalogue.RoleOf(catalogue.Statuses[issue.StatusId]) == IssueStatusRole.DONE;
        if (inDone == (into == IssueStatusRole.DONE))
        {
            return null;
        }

        var target = catalogue.StatusIn(into) ?? throw new InvalidOperationException(
            $"Project {project.Id} has no status holding the {into} role, and a role cannot be removed.");
        var outcome = await transitions.MoveGatedAsync(userId, project, issue, target.Id, cancellationToken);
        return outcome is TransitionOutcome.Moved ? null : new IssueWrite.NotMoved(outcome);
    }

    /// <summary>
    /// Applies <see cref="IssueReleaseRules.Edit"/> over what the database says now. The stack is share-locked before it is read
    /// whenever the issue may end up in its open release, so an archive cannot interleave (TP-019). An unknown or another
    /// project's stack is the form's <c>stackId</c>, not a 404.
    /// </summary>
    private async Task<PlacementResult> DecidePlacementAsync(
        Guid projectId,
        bool isEpic,
        IssuePlacement current,
        StackChoice stack,
        IssueReleaseIntent? intent,
        CancellationToken cancellationToken)
    {
        var release = await db.ReleaseSlotAsync(current.ReleaseId, cancellationToken);
        StackFacts? facts = null;
        if (IssueReleaseRules.StackAfter(current, stack) is { } stackId && (stack.Sent || intent == IssueReleaseIntent.TARGET))
        {
            facts = await db.StackFactsAsync(projectId, stackId, holding: true, cancellationToken);
            if (facts is null)
            {
                return new PlacementResult(
                    new IssueWrite.Invalid(FieldErrors.One("stackId", "Choose one of this project's own stacks.")), current, null);
            }
        }

        return IssueReleaseRules.Edit(isEpic, current, release, stack, intent, facts) switch
        {
            PlacementDecision.Refused refused => new PlacementResult(new IssueWrite.Refused(refused.Type, refused.Detail), current, facts),
            PlacementDecision.Placed placed => new PlacementResult(null, placed.Next, facts),
            _ => throw new InvalidOperationException("A placement decision is a refusal or a placement."),
        };
    }

    /// <summary>One history row per stack, target and include change, beside the write's own <c>issue.updated</c>.</summary>
    private void AuditPlacement(
        ProjectEntity project, Guid userId, IssueRow issue, IssuePlacement before, PlacementResult placed, DateTimeOffset now)
    {
        foreach (var (action, changes) in PlacementHistory.Entries(issue.IssueKey, before, placed.Placement, placed.Stack))
        {
            Audit(project, userId, issue, action, changes, now);
        }
    }

    private static void CountPlacement(IssuePlacement before, IssuePlacement after) => PlacementHistory.Count(before, after);

    private async Task<string?> KeyOfParentAsync(IssueRow issue, CancellationToken cancellationToken) =>
        issue.ParentId is { } parentId
            ? await db.Set<IssueRow>().Where(row => row.Id == parentId).Select(row => row.IssueKey)
                .SingleOrDefaultAsync(cancellationToken)
            : null;

    /// <summary>
    /// The live issue a key names in this project. A key is unique per company, so one can name an issue of another project, and
    /// that is not a parent.
    /// </summary>
    private async Task<IssueRow?> ParentOfAsync(string? parentKey, Guid projectId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(parentKey))
        {
            return null;
        }

        var wanted = parentKey.Trim();
        return await db.LiveIssues().AsNoTracking()
            .SingleOrDefaultAsync(issue => issue.ProjectId == projectId && issue.IssueKey == wanted, cancellationToken);
    }

    /// <summary>The assignee must be able to open the project. Null when they can.</summary>
    private async Task<IReadOnlyDictionary<string, IReadOnlyList<string>>?> ReferenceErrorsAsync(
        IssueEdit edit, Guid projectId, CancellationToken cancellationToken)
    {
        if (edit.AssigneeId is { } assignee
            && !(await memberships.IsActiveMemberAsync(CompanyId, assignee, cancellationToken)
                 && await access.CanViewAsync(assignee, projectId, cancellationToken)))
        {
            return FieldErrors.One("assigneeId",
                "That person is not a member of this project, so they would not be able to open the issue you assigned them.");
        }

        return null;
    }

    /// <summary>The audit row and the coalesced projection trigger, saved with the write itself.</summary>
    private async Task AuditAsync(
        ProjectEntity project, Guid userId, IssueRow issue, string action, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await outbox.RecordCoalescedAsync(OutboxEvents.IssuesChanged, cancellationToken);
        Audit(project, userId, issue, action, new JsonObject { ["key"] = issue.IssueKey, ["title"] = issue.Title }, now);
    }

    private void Audit(ProjectEntity project, Guid userId, IssueRow issue, string action, JsonObject changes, DateTimeOffset now) =>
        db.Add(AuditEventEntity.Record(
            ids.NewId(), CompanyId, project.Id, userId, token.Token?.TokenId, action, "issue", [issue.Id], changes.ToJsonString(), now));

    /// <summary>
    /// One event per issue handed to somebody, never coalesced: each names one person. Nothing for unassigned work, nor for an
    /// edit that left the assignee where it was.
    /// </summary>
    private void AnnounceAssignment(IssueRow issue, Guid? previousAssignee)
    {
        if (issue.AssigneeId is not { } assignee || assignee == previousAssignee)
        {
            return;
        }

        outbox.Record(
            IssueAssignedEvent.AggregateType,
            issue.Id,
            OutboxEvents.ItemAssigned,
            new IssueAssignedEvent(ids.NewId(), issue.Id, issue.Title, issue.ProjectId, assignee));
    }

    /// <summary>False when another write moved <c>lock_version</c> first.</summary>
    private async Task<bool> SavedAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }

    private async Task<IssueWrite> TracedAsync(string span, Guid userId, Func<Activity?, Task<IssueWrite>> write)
    {
        using var activity = TrackerTelemetry.Source.StartActivity(span);
        activity?.SetTag(TelemetryAttributes.CompanyId, CompanyId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        try
        {
            var outcome = await write(activity);
            activity?.SetTag(TelemetryAttributes.Outcome, outcome.Name);
            return outcome;
        }
        catch (Exception failure)
        {
            activity.Failed(failure);
            throw;
        }
    }
}

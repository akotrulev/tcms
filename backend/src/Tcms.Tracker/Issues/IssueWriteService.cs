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
    IProjectKeys keys,
    IProjectAccess access,
    ICompanyMembershipRepository memberships,
    IOutbox outbox,
    ICompanyContext companyContext,
    ITokenContext token,
    TimeProvider time,
    IIdGenerator ids) : IIssueWriteService
{
    private const string WriteIssue = "issue:write";
    private const string Contribute = "project:contribute";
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

    /// <summary>Soft delete, refused while anything hangs off the issue: the choice between a cascade and orphans is not made here.</summary>
    public Task<IssueWrite> DeleteAsync(Guid userId, string key, CancellationToken cancellationToken) =>
        OnIssueAsync(userId, key, Contribute, null, async (project, issue) =>
        {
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

        var opening = catalogue.Opening() ?? throw new InvalidOperationException(
            $"Project {project.Id} has no issue statuses. tcms_seed_project_defaults creates them and is idempotent; a project "
            + "without them predates V3 and the backfill missed it.");

        var now = time.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var stack = body.StackId is { } stackId ? StackChoice.Set(stackId) : StackChoice.Unsaid;
        var placed = await DecidePlacementAsync(
            project.Id, type!.Level == IssueLevel.EPIC, IssuePlacement.None, stack, body.Release, cancellationToken);
        if (placed.Refusal is { } refusal)
        {
            return refusal;
        }

        var allocated = await keys.AllocateAsync(project.Id, 1, cancellationToken);
        var created = IssueRow.Create(
            ids.NewId(), CompanyId, project.Id, allocated.KeyAt(0), allocated.SeqAt(0), type.Id, opening.Id, parent?.Id, edit,
            placed.Placement, body.AgentEligible == true, userId, intent, now);
        db.Add(created);
        await AuditAsync(project, userId, created, "issue.created", now, cancellationToken);
        AuditPlacement(project, userId, created, IssuePlacement.None, placed, now);
        AnnounceAssignment(created, previousAssignee: null);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException race) when (race.InnerException is PostgresException { ConstraintName: IdempotencyIndex })
        {
            // Two requests of one intent raced past the read: the loser answers with the winner's issue.
            await transaction.RollbackAsync(cancellationToken);
            db.ChangeTracker.Clear();
            return await ReplayAsync(userId, project, intent, cancellationToken)
                ?? throw new InvalidOperationException("The idempotency key collided and its issue is not readable.");
        }

        await files.ClaimNamedAsync(
            userId, project.Id, created.Description, AttachmentOwner.Issue, created.Id, cancellationToken);
        var view = await views.ViewOfAsync(userId, created, project, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        TrackerTelemetry.IssuesCreated.Add(
            1, new KeyValuePair<string, object?>(TrackerTelemetry.LevelTag, type.Level.ToString().ToLowerInvariant()));
        return new IssueWrite.Created(view);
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

        var agentEligible = patch.Has("agentEligible") ? request.AgentEligible == true : issue.AgentEligible;
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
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
        issue.ApplyEdit(edit, placed.Placement, parent?.Id, prUrl, agentEligible, userId, now);

        await AuditAsync(project, userId, issue, "issue.updated", now, cancellationToken);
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

        AnnounceAssignment(issue, wasAssignedTo);
        if (!await SavedAsync(cancellationToken))
        {
            return new IssueWrite.Stale();
        }

        if (patch.Has("description"))
        {
            await files.ClaimNamedAsync(
                userId, project.Id, issue.Description, AttachmentOwner.Issue, issue.Id, cancellationToken);
        }

        var view = await views.ViewOfAsync(userId, issue, project, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        CountPlacement(before, placed.Placement);
        return new IssueWrite.Updated(view);
    }

    /// <summary>Moves the work into the stack's open release, targeting it first when the issue has none. Already in: unchanged.</summary>
    public Task<IssueWrite> IncludeAsync(Guid userId, string key, CancellationToken cancellationToken) =>
        TracedAsync(TrackerTelemetry.IssueIncludeSpan, userId, activity =>
            OnIssueAsync(userId, key, WriteIssue, activity, (project, issue) => MoveWorkAsync(
                userId, project, issue, async (current, release, isEpic) =>
                {
                    var stack = current.StackId is { } stackId && current.ReleaseId is null
                        ? await db.StackFactsAsync(project.Id, stackId, holding: true, cancellationToken)
                        : null;
                    return IssueReleaseRules.Include(isEpic, current, release, stack);
                },
                cancellationToken), cancellationToken));

    /// <summary>Takes the work out of the release and keeps the target. Not in it: unchanged.</summary>
    public Task<IssueWrite> ExcludeAsync(Guid userId, string key, CancellationToken cancellationToken) =>
        TracedAsync(TrackerTelemetry.IssueExcludeSpan, userId, activity =>
            OnIssueAsync(userId, key, WriteIssue, activity, (project, issue) => MoveWorkAsync(
                userId, project, issue,
                (current, release, _) => Task.FromResult(IssueReleaseRules.Exclude(current, release)),
                cancellationToken), cancellationToken));

    private async Task<IssueWrite> MoveWorkAsync(
        Guid userId,
        ProjectEntity project,
        IssueRow issue,
        Func<IssuePlacement, ReleaseSlot?, bool, Task<PlacementDecision>> decide,
        CancellationToken cancellationToken)
    {
        var catalogue = await IssueCatalogue.LoadAsync(db, [project.Id], cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var before = IssuePlacement.Of(issue);
        var release = await db.ReleaseSlotAsync(before.ReleaseId, cancellationToken);
        var decision = await decide(before, release, catalogue.TypeRow(issue.TypeId)!.Level == IssueLevel.EPIC);
        if (decision is PlacementDecision.Refused refused)
        {
            return new IssueWrite.Refused(refused.Type, refused.Detail);
        }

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
        CountPlacement(before, next);
        return new IssueWrite.Updated(view);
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
        var after = placed.Placement;
        if (before.StackId != after.StackId)
        {
            Audit(
                project, userId, issue, "issue.stack_set",
                new JsonObject
                {
                    ["key"] = issue.IssueKey,
                    ["stackId"] = after.StackId,
                    ["stack"] = after.StackId is null ? null : placed.Stack?.Name,
                    ["previousStackId"] = before.StackId,
                },
                now);
        }

        if (before.ReleaseId != after.ReleaseId)
        {
            Audit(
                project, userId, issue, after.ReleaseId is null ? "issue.release_left" : "issue.release_targeted",
                new JsonObject
                {
                    ["key"] = issue.IssueKey,
                    ["releaseId"] = after.ReleaseId,
                    ["version"] = placed.Stack?.OpenRelease is { } open && open.Id == after.ReleaseId ? open.Version : null,
                    ["previousReleaseId"] = before.ReleaseId,
                },
                now);
        }

        if (before.Included != after.Included)
        {
            Audit(
                project, userId, issue, after.Included ? "issue.release_included" : "issue.release_excluded",
                new JsonObject { ["key"] = issue.IssueKey, ["releaseId"] = after.ReleaseId }, now);
        }
    }

    private static void CountPlacement(IssuePlacement before, IssuePlacement after)
    {
        if (before.StackId != after.StackId)
        {
            CountChange("stack");
        }

        if (before.ReleaseId != after.ReleaseId)
        {
            CountChange(after.ReleaseId is null ? "leave" : "target");
        }

        if (before.Included != after.Included)
        {
            CountChange(after.Included ? "include" : "exclude");
        }
    }

    private static void CountChange(string change) =>
        TrackerTelemetry.IssuePlacementsChanged.Add(1, new KeyValuePair<string, object?>("change", change));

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

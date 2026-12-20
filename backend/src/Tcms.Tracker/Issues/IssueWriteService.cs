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
using AuditEventEntity = Tcms.Tenancy.Persistence.AuditEvent;
using IssueRow = Tcms.Tracker.Persistence.Issue;
using ProjectEntity = Tcms.Project.Persistence.Project;
using ReleaseRow = Tcms.Tracker.Persistence.Release;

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
        var allocated = await keys.AllocateAsync(project.Id, 1, cancellationToken);
        var created = IssueRow.Create(
            ids.NewId(), CompanyId, project.Id, allocated.KeyAt(0), allocated.SeqAt(0), type!.Id, opening.Id, parent?.Id, edit,
            body.AgentEligible == true, userId, intent, now);
        db.Add(created);
        await AuditAsync(project, userId, created, "issue.created", now, cancellationToken);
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
        var now = time.GetUtcNow();
        var wasAssignedTo = issue.AssigneeId;
        var prUrlChanged = !string.Equals(prUrl, issue.PrUrl, StringComparison.Ordinal);
        var eligibilityChanged = agentEligible != issue.AgentEligible;
        issue.ApplyEdit(edit, parent?.Id, prUrl, agentEligible, userId, now);

        await AuditAsync(project, userId, issue, "issue.updated", now, cancellationToken);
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
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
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
        return new IssueWrite.Updated(view);
    }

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

    /// <summary>The assignee must be able to open the project, and the release must be the project's own. Null when both hold.</summary>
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

        if (edit.ReleaseId is { } releaseId
            && !await db.Set<ReleaseRow>().AnyAsync(
                release => release.Id == releaseId && release.ProjectId == projectId, cancellationToken))
        {
            return FieldErrors.One("releaseId",
                "That release belongs to another project. A version shipped from two projects is two releases, and an issue can "
                + "only target its own project's.");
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

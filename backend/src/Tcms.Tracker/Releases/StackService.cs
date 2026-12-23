using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using AuditEventRow = Tcms.Tenancy.Persistence.AuditEvent;
using IssueRow = Tcms.Tracker.Persistence.Issue;
using ProjectEntity = Tcms.Project.Persistence.Project;
using ReleaseRow = Tcms.Tracker.Persistence.Release;
using StackRow = Tcms.Tracker.Persistence.Stack;
using StackView = Tcms.Http.Contract.Stack;

namespace Tcms.Tracker.Releases;

/// <summary>
/// A project's stacks (plan 036). Every write is one transaction holding the stack's row lock, its release change, an audit row
/// and a <see cref="StackChanged"/> event; an archive and a targeting of the open release are decided one after the other, and
/// the second reads what the first committed. Reading costs <c>project:read</c>, writing <c>project:settings</c>. The test
/// procedure also takes a signed-in person, because every tester's assistant follows it (plan 044).
/// </summary>
internal sealed class StackService(
    TcmsDbContext db,
    ProjectScope scope,
    TrackerAudit audit,
    IOutbox outbox,
    ITokenContext token,
    ICompanyContext companyContext,
    IIdGenerator ids,
    TimeProvider time) : IProjectStacks
{
    public const int MaxIdempotencyKey = 200;

    private const string Read = "project:read";
    private const string Settings = "project:settings";
    private const string NameIndex = "uq_stack_name";
    private const string CreatedAction = "stack.created";
    private const string KeyMember = "idempotencyKey";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public async Task<bool> IsActiveInProjectAsync(Guid projectId, Guid stackId, CancellationToken cancellationToken) =>
        await db.Set<StackRow>().AsNoTracking().AnyAsync(
            stack => stack.Id == stackId && stack.ProjectId == projectId && stack.ArchivedAt == null, cancellationToken);

    public Task<TrackerGate<IReadOnlyList<StackView>>> ListAsync(
        Guid userId, Guid projectId, bool includeArchived, CancellationToken cancellationToken) =>
        scope.GatedAsync(
            userId, projectId, Read, project => ViewsAsync(project.Id, includeArchived, cancellationToken), cancellationToken);

    public Task<TrackerGate<StackOutcome>> CreateAsync(
        Guid userId, Guid projectId, StackBody? body, string? idempotencyKey, CancellationToken cancellationToken) =>
        TracedAsync("create", userId, () => scope.GatedAsync(
            userId, projectId, Settings, project => ApplyCreateAsync(userId, project, body, idempotencyKey, cancellationToken), cancellationToken));

    /// <summary>A rename, and the test procedure when the request carried one.</summary>
    /// <param name="sendsProcedure">The body had a <c>testProcedure</c> member, whatever its value.</param>
    public Task<TrackerGate<StackOutcome>> UpdateAsync(
        Guid userId, Guid stackId, StackNameBody body, bool sendsProcedure, CancellationToken cancellationToken) =>
        TracedAsync("rename", userId, () => ApplyOrRefuseUpdateAsync(userId, stackId, body, sendsProcedure, cancellationToken));

    public Task<TrackerGate<StackOutcome>> ReorderAsync(
        Guid userId, Guid projectId, StackOrderBody? body, CancellationToken cancellationToken) =>
        TracedAsync("reorder", userId, () => scope.GatedAsync(
            userId, projectId, Settings, project => ApplyReorderAsync(userId, project, body, cancellationToken), cancellationToken));

    public Task<TrackerGate<StackOutcome>> ArchiveAsync(Guid userId, Guid stackId, CancellationToken cancellationToken) =>
        TracedAsync("archive", userId, () => OnStackAsync(
            userId, stackId, stack => ApplyArchiveAsync(userId, stack, cancellationToken), cancellationToken));

    public Task<TrackerGate<StackOutcome>> UnarchiveAsync(Guid userId, Guid stackId, CancellationToken cancellationToken) =>
        TracedAsync("unarchive", userId, () => OnStackAsync(
            userId, stackId, stack => ApplyUnarchiveAsync(userId, stack, cancellationToken), cancellationToken));

    public Task<TrackerGate<StackOutcome>> DeleteAsync(Guid userId, Guid stackId, CancellationToken cancellationToken) =>
        TracedAsync("delete", userId, () => OnStackAsync(
            userId, stackId, stack => ApplyDeleteAsync(userId, stack, cancellationToken), cancellationToken));

    /// <summary>
    /// The importer's un-gated read-or-make of the project's "Imported" stack (plan 036 §2): any stack of that name is reused, in
    /// any state, so a Manager's own "Imported" never gains a twin. A new one is archived, goes last and has no open release. Runs
    /// in the importer's transaction.
    /// </summary>
    internal async Task<StackRow> ImportedStackAsync(Guid projectId, Guid actorId, CancellationToken cancellationToken)
    {
        var stacks = await db.Set<StackRow>().Where(stack => stack.ProjectId == projectId).ToListAsync(cancellationToken);
        if (stacks.FirstOrDefault(stack => string.Equals(stack.Name, ImportedName, StringComparison.OrdinalIgnoreCase)) is { } held)
        {
            return held;
        }

        var now = time.GetUtcNow();
        var created = StackRow.Create(
            ids.NewId(), CompanyId, projectId, ImportedName, stacks.Select(stack => stack.Position + 1).DefaultIfEmpty(0).Max(), actorId, now);
        created.Archive(actorId, now);
        db.Add(created);
        Raise(projectId, created, actorId, "created", "stack.created", new JsonObject { ["name"] = ImportedName, ["imported"] = true }, now);
        await db.SaveChangesAsync(cancellationToken);
        return created;
    }

    public const string ImportedName = "Imported";

    private async Task<StackOutcome> ApplyCreateAsync(
        Guid userId, ProjectEntity project, StackBody? body, string? idempotencyKey, CancellationToken cancellationToken)
    {
        var key = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim();
        if (key?.Length > MaxIdempotencyKey)
        {
            return new StackOutcome.Invalid(
                FieldErrors.One("Idempotency-Key", $"Send a key of at most {MaxIdempotencyKey} characters."));
        }

        if (await ReplayOfAsync(userId, project.Id, key, cancellationToken) is { } replay)
        {
            return new StackOutcome.Replayed(replay);
        }

        var name = StackRules.NameOf(body?.Name);
        var firstVersion = StackRules.FirstVersionOf(body?.FirstVersion);
        var errors = new FieldErrors();
        foreach (var (field, messages) in StackRules.NameRefusal(name) ?? new Dictionary<string, IReadOnlyList<string>>())
        {
            errors.Add(field, messages[0]);
        }

        if (ReleaseRules.Refusal(firstVersion) is { } versionRefusal)
        {
            errors.Add("firstVersion", versionRefusal.Errors["version"][0]);
        }

        if (!errors.IsEmpty)
        {
            return new StackOutcome.Invalid(errors.ToDictionary());
        }

        try
        {
            return await InsertAsync(userId, project, name, firstVersion, key, cancellationToken);
        }
        catch (DbUpdateException race) when (race.InnerException is PostgresException { ConstraintName: NameIndex })
        {
            db.ChangeTracker.Clear();
            return await ReplayOfAsync(userId, project.Id, key, cancellationToken) is { } replayed
                ? new StackOutcome.Replayed(replayed)
                : new StackOutcome.NameTaken(name);
        }
    }

    private async Task<StackOutcome> InsertAsync(
        Guid userId, ProjectEntity project, string name, string firstVersion, string? key, CancellationToken cancellationToken)
    {
        await using var transaction = await WriteTransaction.BeginAsync(db, cancellationToken);
        var stacks = await db.Set<StackRow>().AsNoTracking()
            .Where(stack => stack.ProjectId == project.Id)
            .Select(stack => new { stack.Id, stack.Name, stack.ArchivedAt, stack.Position })
            .ToListAsync(cancellationToken);
        if (StackRules.NameTaken(stacks.Select(stack => (stack.Id, stack.Name)), name, null))
        {
            return new StackOutcome.NameTaken(name);
        }

        var now = time.GetUtcNow();
        var position = stacks.Where(stack => stack.ArchivedAt is null).Select(stack => stack.Position + 1).DefaultIfEmpty(0).Max();
        var stack = StackRow.Create(ids.NewId(), CompanyId, project.Id, name, position, userId, now);
        var release = ReleaseRow.Create(ids.NewId(), CompanyId, project.Id, stack.Id, firstVersion, null, null, userId, now);
        db.Add(stack);
        db.Add(release);
        var changes = new JsonObject { ["name"] = name, ["firstVersion"] = firstVersion };
        if (key is not null)
        {
            changes[KeyMember] = key;
        }

        Raise(project.Id, stack, userId, "created", CreatedAction, changes, now);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        TrackerTelemetry.StacksWritten.Add(1, Operation("create"));
        return new StackOutcome.Created(await ViewOfAsync(stack, cancellationToken));
    }

    /// <summary>
    /// Reach, then the person where the procedure was sent, then the key: an assistant's credential may lack
    /// <c>project:settings</c>, and what it is told of a procedure is that only a person sets one.
    /// </summary>
    private async Task<TrackerGate<StackOutcome>> ApplyOrRefuseUpdateAsync(
        Guid userId, Guid stackId, StackNameBody body, bool sendsProcedure, CancellationToken cancellationToken)
    {
        if (await db.Set<StackRow>().SingleOrDefaultAsync(row => row.Id == stackId, cancellationToken) is not { } stack
            || await scope.VisibleAsync(userId, stack.ProjectId, cancellationToken) is null)
        {
            return new TrackerGate<StackOutcome>.Unreachable();
        }

        if (sendsProcedure && token.Token is not null)
        {
            return new TrackerGate<StackOutcome>.Allowed(new StackOutcome.PersonRequired());
        }

        return await scope.GatedAsync(
            userId, stack.ProjectId, Settings,
            _ => ApplyUpdateAsync(userId, stack, body, sendsProcedure, cancellationToken),
            cancellationToken);
    }

    private async Task<StackOutcome> ApplyUpdateAsync(
        Guid userId, StackRow stack, StackNameBody body, bool sendsProcedure, CancellationToken cancellationToken)
    {
        var name = StackRules.NameOf(body.Name);
        var procedure = StackRules.ProcedureOf(body.TestProcedure);
        if ((StackRules.NameRefusal(name) ?? StackRules.ProcedureRefusal(procedure)) is { } refused)
        {
            return new StackOutcome.Invalid(refused);
        }

        try
        {
            await using var transaction = await WriteTransaction.BeginAsync(db, cancellationToken);
            await Hold(stack, cancellationToken);
            var renamed = !string.Equals(stack.Name, name, StringComparison.Ordinal);
            var reprocedured = sendsProcedure && !string.Equals(stack.TestProcedure, procedure, StringComparison.Ordinal);
            if (renamed && await NameTakenAsync(stack.ProjectId, name, stack.Id, cancellationToken))
            {
                return new StackOutcome.NameTaken(name);
            }

            if (!renamed && !reprocedured)
            {
                return new StackOutcome.Written(await ViewOfAsync(stack, cancellationToken));
            }

            var now = time.GetUtcNow();
            var previous = stack.Name;
            stack.Edit(name, reprocedured ? procedure : stack.TestProcedure, userId, now);
            if (renamed)
            {
                Raise(stack.ProjectId, stack, userId, "renamed", "stack.renamed", new JsonObject { ["from"] = previous, ["to"] = name }, now);
            }

            if (reprocedured)
            {
                Raise(
                    stack.ProjectId, stack, userId, "procedure_changed", "stack.test_procedure_changed",
                    new JsonObject { ["name"] = name, ["cleared"] = procedure is null }, now);
            }

            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            CountUpdate(renamed, reprocedured);
            return new StackOutcome.Written(await ViewOfAsync(stack, cancellationToken));
        }
        catch (DbUpdateConcurrencyException)
        {
            return new StackOutcome.Stale();
        }
        catch (DbUpdateException race) when (race.InnerException is PostgresException { ConstraintName: NameIndex })
        {
            return new StackOutcome.NameTaken(name);
        }
    }

    private static void CountUpdate(bool renamed, bool reprocedured)
    {
        if (renamed)
        {
            TrackerTelemetry.StacksWritten.Add(1, Operation("rename"));
        }

        if (reprocedured)
        {
            TrackerTelemetry.StacksWritten.Add(1, Operation("test_procedure"));
        }
    }

    private async Task<StackOutcome> ApplyReorderAsync(
        Guid userId, ProjectEntity project, StackOrderBody? body, CancellationToken cancellationToken)
    {
        if (body?.StackIds is not { } submitted)
        {
            return new StackOutcome.Invalid(FieldErrors.One("stackIds", "Send the order: every active stack's id, once, in the order wanted."));
        }

        try
        {
            await using var transaction = await WriteTransaction.BeginAsync(db, cancellationToken);
            await db.LockStacksOfAsync(project.Id, cancellationToken);
            var active = await db.Set<StackRow>()
                .Where(stack => stack.ProjectId == project.Id && stack.ArchivedAt == null)
                .ToListAsync(cancellationToken);
            if (!StackRules.IsCompleteOrder(submitted, [.. active.Select(stack => stack.Id)]))
            {
                return new StackOutcome.OrderIncomplete(StackRules.OrderRefusal(active.Count));
            }

            var now = time.GetUtcNow();
            var byId = active.ToDictionary(stack => stack.Id);
            for (var position = 0; position < submitted.Count; position++)
            {
                var stack = byId[submitted[position]];
                if (stack.Position == position)
                {
                    continue;
                }

                var from = stack.Position;
                stack.MoveTo(position, userId, now);
                Raise(
                    project.Id, stack, userId, "moved", "stack.moved",
                    new JsonObject { ["from"] = from, ["to"] = position }, now);
            }

            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            TrackerTelemetry.StacksWritten.Add(1, Operation("reorder"));
        }
        catch (DbUpdateConcurrencyException)
        {
            return new StackOutcome.Stale();
        }

        return new StackOutcome.Reordered(await ViewsAsync(project.Id, false, cancellationToken));
    }

    private async Task<StackOutcome> ApplyArchiveAsync(Guid userId, StackRow stack, CancellationToken cancellationToken)
    {
        try
        {
            await using var transaction = await WriteTransaction.BeginAsync(db, cancellationToken);
            await Hold(stack, cancellationToken);
            if (stack.ArchivedAt is not null)
            {
                return new StackOutcome.Written(await ViewOfAsync(stack, cancellationToken));
            }

            var releases = await db.Set<ReleaseRow>().Where(release => release.StackId == stack.Id).ToListAsync(cancellationToken);
            var open = releases.FirstOrDefault(release => release.Status == nameof(ReleaseStatus.OPEN));
            var holding = open is null
                ? 0
                : await db.Set<IssueRow>().CountAsync(issue => issue.ReleaseId == open.Id && issue.DeletedAt == null, cancellationToken);
            var cut = releases
                .Where(release => release.Status == nameof(ReleaseStatus.CUT))
                .OrderByDescending(release => release.SortKey, StringComparer.Ordinal)
                .FirstOrDefault();
            if (StackRules.InUseDetail(stack.Name, holding, cut?.Version) is { } detail)
            {
                return new StackOutcome.InUse(detail);
            }

            var now = time.GetUtcNow();
            var cleared = open is null ? 0 : await ReleaseOfDeletedIssuesAsync(open.Id, cancellationToken);
            if (open is not null)
            {
                db.Remove(open);
            }

            stack.Archive(userId, now);
            Raise(stack.ProjectId, stack, userId, "archived", "stack.archived", new JsonObject { ["name"] = stack.Name }, now);
            if (cleared > 0)
            {
                await outbox.RecordCoalescedAsync(OutboxEvents.IssuesChanged, cancellationToken);
            }

            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            TrackerTelemetry.StacksWritten.Add(1, Operation("archive"));
            return new StackOutcome.Written(await ViewOfAsync(stack, cancellationToken));
        }
        catch (DbUpdateConcurrencyException)
        {
            return new StackOutcome.Stale();
        }
    }

    private async Task<StackOutcome> ApplyUnarchiveAsync(Guid userId, StackRow stack, CancellationToken cancellationToken)
    {
        try
        {
            await using var transaction = await WriteTransaction.BeginAsync(db, cancellationToken);
            await Hold(stack, cancellationToken);
            if (stack.ArchivedAt is null)
            {
                return new StackOutcome.Written(await ViewOfAsync(stack, cancellationToken));
            }

            if (await NameTakenAsync(stack.ProjectId, stack.Name, stack.Id, cancellationToken, activeOnly: true))
            {
                return new StackOutcome.NameTaken(stack.Name);
            }

            var now = time.GetUtcNow();
            var versions = await db.Set<ReleaseRow>().AsNoTracking()
                .Where(release => release.StackId == stack.Id)
                .Select(release => new { release.Version, release.SortKey })
                .ToListAsync(cancellationToken);
            var last = versions.OrderByDescending(release => release.SortKey, StringComparer.Ordinal).FirstOrDefault()?.Version;
            var next = NextVersion.After(last, versions.Select(release => release.Version));
            var position = await db.Set<StackRow>().AsNoTracking()
                .Where(other => other.ProjectId == stack.ProjectId && other.ArchivedAt == null)
                .Select(other => (int?)other.Position)
                .MaxAsync(cancellationToken) + 1 ?? 0;
            stack.Unarchive(position, userId, now);
            db.Add(ReleaseRow.Create(ids.NewId(), CompanyId, stack.ProjectId, stack.Id, next, null, null, userId, now));
            Raise(
                stack.ProjectId, stack, userId, "unarchived", "stack.unarchived",
                new JsonObject { ["name"] = stack.Name, ["openedVersion"] = next }, now);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            TrackerTelemetry.StacksWritten.Add(1, Operation("unarchive"));
            return new StackOutcome.Written(await ViewOfAsync(stack, cancellationToken));
        }
        catch (DbUpdateConcurrencyException)
        {
            return new StackOutcome.Stale();
        }
    }

    private async Task<StackOutcome> ApplyDeleteAsync(Guid userId, StackRow stack, CancellationToken cancellationToken)
    {
        try
        {
            await using var transaction = await WriteTransaction.BeginAsync(db, cancellationToken);
            await Hold(stack, cancellationToken);
            var carried = await db.Set<IssueRow>().AnyAsync(issue => issue.StackId == stack.Id, cancellationToken);
            var releases = await db.Set<ReleaseRow>().Where(release => release.StackId == stack.Id).ToListAsync(cancellationToken);
            var onlyOpenAndEmpty = releases is [{ Status: nameof(ReleaseStatus.OPEN) } only]
                && !await db.Set<IssueRow>().AnyAsync(issue => issue.ReleaseId == only.Id, cancellationToken);
            if (!StackRules.IsDeletable(carried, releases.Count, onlyOpenAndEmpty))
            {
                return new StackOutcome.HasHistory(StackRules.HistoryDetail(stack.Name));
            }

            var now = time.GetUtcNow();
            Raise(stack.ProjectId, stack, userId, "deleted", "stack.deleted", new JsonObject { ["name"] = stack.Name }, now);
            db.RemoveRange(releases);
            db.Remove(stack);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            TrackerTelemetry.StacksWritten.Add(1, Operation("delete"));
            return new StackOutcome.Deleted();
        }
        catch (DbUpdateConcurrencyException)
        {
            return new StackOutcome.Stale();
        }
    }

    /// <summary>
    /// The stack first, then the gate on the project that owns it: an id that names no stack cannot be told 403 without inventing
    /// which project it failed on.
    /// </summary>
    private async Task<TrackerGate<StackOutcome>> OnStackAsync(
        Guid userId, Guid stackId, Func<StackRow, Task<StackOutcome>> write, CancellationToken cancellationToken) =>
        await db.Set<StackRow>().SingleOrDefaultAsync(row => row.Id == stackId, cancellationToken) is { } stack
            ? await scope.GatedAsync(userId, stack.ProjectId, Settings, _ => write(stack), cancellationToken)
            : new TrackerGate<StackOutcome>.Unreachable();

    /// <summary>Takes the stack's row lock, then re-reads the row: what the caller loaded before the lock may have moved.</summary>
    private async Task Hold(StackRow stack, CancellationToken cancellationToken)
    {
        await db.LockStackAsync(stack.Id, cancellationToken);
        await db.Entry(stack).ReloadAsync(cancellationToken);
    }

    private async Task<bool> NameTakenAsync(
        Guid projectId, string name, Guid excluding, CancellationToken cancellationToken, bool activeOnly = false) =>
        StackRules.NameTaken(
            (await db.Set<StackRow>().AsNoTracking()
                .Where(stack => stack.ProjectId == projectId && (!activeOnly || stack.ArchivedAt == null))
                .Select(stack => new { stack.Id, stack.Name })
                .ToListAsync(cancellationToken)).Select(stack => (stack.Id, stack.Name)),
            name,
            excluding);

    /// <summary>
    /// A release goes only once nothing points at it. A live issue stops the archive; a deleted one is let go of here, because
    /// <c>ck_issue_release_included</c> forbids the foreign key's <c>SET NULL</c> from leaving <c>release_included_at</c> behind.
    /// </summary>
    private Task<int> ReleaseOfDeletedIssuesAsync(Guid releaseId, CancellationToken cancellationToken) =>
        db.Set<IssueRow>()
            .Where(issue => issue.ReleaseId == releaseId && issue.DeletedAt != null)
            .ExecuteUpdateAsync(
                set => set.SetProperty(issue => issue.ReleaseId, (Guid?)null).SetProperty(issue => issue.ReleaseIncludedAt, (DateTime?)null),
                cancellationToken);

    private void Raise(
        Guid projectId, StackRow stack, Guid userId, string change, string action, JsonObject changes, DateTimeOffset now)
    {
        audit.Record(projectId, userId, action, "stack", stack.Id, changes, now);
        outbox.Record(StackChanged.Aggregate, stack.Id, StackChanged.EventType, new StackChanged(CompanyId, projectId, stack.Id, change));
    }

    /// <summary>The stack this key made for this person, if any: the key lives in the creation's audit row, which is written with it.</summary>
    private async Task<StackView?> ReplayOfAsync(Guid userId, Guid projectId, string? key, CancellationToken cancellationToken)
    {
        if (key is null)
        {
            return null;
        }

        var made = await db.Set<AuditEventRow>().AsNoTracking()
            .Where(row => row.ProjectId == projectId && row.ActorUserId == userId && row.Action == CreatedAction)
            .OrderByDescending(row => row.OccurredAt).ThenBy(row => row.Id)
            .Take(MaxIdempotencyKey)
            .ToListAsync(cancellationToken);
        var stackId = made
            .Where(row => row.Changes is not null && JsonNode.Parse(row.Changes)?[KeyMember]?.GetValue<string>() == key)
            .Select(row => row.TargetIds[0])
            .FirstOrDefault();
        return stackId != Guid.Empty
            && await db.Set<StackRow>().AsNoTracking().SingleOrDefaultAsync(row => row.Id == stackId, cancellationToken) is { } stack
                ? await ViewOfAsync(stack, cancellationToken)
                : null;
    }

    private async Task<IReadOnlyList<StackView>> ViewsAsync(Guid projectId, bool includeArchived, CancellationToken cancellationToken)
    {
        var query = db.Set<StackRow>().AsNoTracking().Where(stack => stack.ProjectId == projectId);
        if (!includeArchived)
        {
            query = query.Where(stack => stack.ArchivedAt == null);
        }

        return await RenderAsync(
            projectId,
            await query.OrderBy(stack => stack.ArchivedAt != null).ThenBy(stack => stack.Position)
                .ThenBy(stack => stack.Name).ThenBy(stack => stack.Id).ToListAsync(cancellationToken),
            cancellationToken);
    }

    private async Task<StackView> ViewOfAsync(StackRow stack, CancellationToken cancellationToken) =>
        (await RenderAsync(stack.ProjectId, [stack], cancellationToken))[0];

    /// <summary>The wire view of each stack: its open release and how many live issues carry it.</summary>
    private async Task<IReadOnlyList<StackView>> RenderAsync(
        Guid projectId, IReadOnlyList<StackRow> stacks, CancellationToken cancellationToken)
    {
        var open = (await db.Set<ReleaseRow>().AsNoTracking()
                .Where(release => release.ProjectId == projectId && release.Status == nameof(ReleaseStatus.OPEN))
                .ToListAsync(cancellationToken))
            .ToDictionary(release => release.StackId);
        var counts = (await db.Set<IssueRow>().AsNoTracking()
                .Where(issue => issue.ProjectId == projectId && issue.DeletedAt == null && issue.StackId != null)
                .GroupBy(issue => issue.StackId)
                .Select(group => new { StackId = group.Key, Count = group.Count() })
                .ToListAsync(cancellationToken))
            .ToDictionary(tally => tally.StackId.GetValueOrDefault(), tally => tally.Count);
        return
        [
            .. stacks.Select(stack => new StackView(
                Instant.Of(stack.ArchivedAt),
                stack.Id,
                counts.GetValueOrDefault(stack.Id),
                stack.Name,
                open.TryGetValue(stack.Id, out var release)
                    ? new ReleaseRef(release.Id, ReleaseStatus.OPEN, Instant.Day(release.TargetDate), release.Version)
                    : null,
                stack.Position,
                stack.ProjectId,
                stack.TestProcedure)),
        ];
    }

    private async Task<TrackerGate<StackOutcome>> TracedAsync(
        string operation, Guid userId, Func<Task<TrackerGate<StackOutcome>>> write)
    {
        using var activity = TrackerTelemetry.Source.StartActivity(TrackerTelemetry.StackWriteSpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, CompanyId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        activity?.SetTag(TrackerTelemetry.OperationTag, operation);
        try
        {
            var gate = await write();
            activity?.SetTag(TelemetryAttributes.Outcome, OutcomeName(gate));
            return gate;
        }
        catch (Exception failure)
        {
            activity.Failed(failure);
            throw;
        }
    }

    private static KeyValuePair<string, object?> Operation(string operation) => new(TrackerTelemetry.OperationTag, operation);

    internal static string OutcomeName(TrackerGate<StackOutcome> gate) => gate switch
    {
        TrackerGate<StackOutcome>.Allowed { Value: StackOutcome.Created } => "created",
        TrackerGate<StackOutcome>.Allowed { Value: StackOutcome.Replayed } => "replayed",
        TrackerGate<StackOutcome>.Allowed { Value: StackOutcome.Written or StackOutcome.Reordered or StackOutcome.Deleted } => "written",
        TrackerGate<StackOutcome>.Allowed { Value: StackOutcome.Stale } => "stale",
        TrackerGate<StackOutcome>.Allowed => "refused",
        TrackerGate<StackOutcome>.Denied => "denied",
        _ => "unreachable",
    };
}

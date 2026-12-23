using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Issues;
using Tcms.Tracker.Releases;
using Tcms.Tracker.Sorting;
using IssueRow = Tcms.Tracker.Persistence.Issue;
using ItemRow = Tcms.Tracker.Persistence.RefinementItem;
using ProjectEntity = Tcms.Project.Persistence.Project;

namespace Tcms.Tracker.Refinement;

/// <summary>
/// Accepting waiting items (plan 048): criteria are added to the refined issue, proposed issues are created under it by the
/// ordinary create, and their needs are linked. One transaction, all of the named items or none. A signed-in person only.
/// </summary>
/// <remarks>
/// The issue is read before any lock, then locked and read again: an edit that landed in between is the ordinary stale write.
/// Its items are locked after it, so two accepts take turns and a filing or a rejection beside them finds them decided.
/// </remarks>
internal sealed partial class RefinementAcceptService(
    TcmsDbContext db,
    ProjectScope scope,
    IProjectAccess access,
    RefinementViews views,
    IssueWriteService issues,
    IssueNeedService needs,
    TrackerAudit audit,
    IOutbox outbox,
    ITokenContext token,
    ICompanyContext companyContext,
    IIdGenerator ids,
    TimeProvider time,
    ILogger<RefinementAcceptService> logger)
{
    private const string WriteIssue = "issue:write";

    /// <summary>One issue this request inserted.</summary>
    private sealed record CreatedChild(Guid ItemId, IssueRow Issue, IssueLevel Level, bool SortRequested);

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public async Task<RefinementReply> AcceptAsync(
        Guid userId, string key, RefinementAcceptInput input, JsonElement body, CancellationToken cancellationToken)
    {
        if (await db.LiveByKeyAsync(key, cancellationToken) is not { } issue
            || await scope.VisibleAsync(userId, issue.ProjectId, cancellationToken) is not { } project)
        {
            return new RefinementReply.NotFound();
        }

        if (token.Token is not null)
        {
            return new RefinementReply.PersonRequired();
        }

        if (!await access.CanDoAsync(userId, project.Id, WriteIssue, cancellationToken))
        {
            return new RefinementReply.Forbidden();
        }

        using var activity = TrackerTelemetry.Source.StartActivity(TrackerTelemetry.RefinementAcceptSpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, CompanyId);
        activity?.SetTag(TelemetryAttributes.ProjectId, project.Id);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        try
        {
            var reply = await AcceptInTransactionAsync(userId, project, issue, input, body, cancellationToken);
            activity?.SetTag(TelemetryAttributes.Outcome, reply.Name);
            return reply;
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            activity.Failed(failure);
            throw;
        }
    }

    /// <summary>Every return before the commit leaves the transaction to roll back, an issue number included.</summary>
    private async Task<RefinementReply> AcceptInTransactionAsync(
        Guid userId,
        ProjectEntity project,
        IssueRow issue,
        RefinementAcceptInput input,
        JsonElement body,
        CancellationToken cancellationToken)
    {
        var readVersion = issue.LockVersion;
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        if (!await LockIssueAsync(issue, cancellationToken))
        {
            return new RefinementReply.NotFound();
        }

        var subject = await RefinementSubject.LoadAsync(db, issue, cancellationToken);
        if (subject.Refusal is { } blocked)
        {
            return blocked;
        }

        if (!RefinementAcceptRules.TryReadRequest(body, input, out var asked, out var refused))
        {
            return new RefinementReply.Invalid(refused);
        }

        var items = await LockItemsAsync(issue.Id, cancellationToken);
        if (Undecidable(items, asked) is { } undecidable)
        {
            return undecidable;
        }

        var waiting = asked
            .Select(one => (Asked: one, Row: items.Single(item => item.Id == one.Sent.ItemId)))
            .Where(one => one.Row.Status == nameof(RefinementItemStatus.PENDING))
            .OrderBy(one => one.Row.Position)
            .ToList();
        if (waiting.Count == 0)
        {
            var unchanged = await views.OfAsync(subject, cancellationToken);
            return new RefinementReply.Accepted(new RefinementAcceptResult([], 0, unchanged));
        }

        if (issue.LockVersion != readVersion)
        {
            return new RefinementReply.Stale();
        }

        var facts = new AcceptFacts(
            subject.ChildTypes(), await db.RefinementStacksAsync(project.Id, cancellationToken));
        var errors = new FieldErrors();
        var accepted = waiting.Select(one => (one.Asked.At, Item: RefinementAcceptRules.Resolve(one.Row, one.Asked, facts, errors)))
            .ToList();
        if (!errors.IsEmpty)
        {
            return new RefinementReply.Invalid(errors.ToDictionary());
        }

        var now = time.GetUtcNow();
        var decided = accepted.Select(one => one.Item).ToList();
        var criteria = await AppendCriteriaAsync(userId, issue, decided, now, cancellationToken);
        var (created, refusedAt) = await DecideAsync(userId, project, subject, accepted, now, cancellationToken);
        if (refusedAt is { } unplaced)
        {
            return new RefinementReply.Invalid(FieldErrors.One(
                $"items[{unplaced}].stackId", "That stack can no longer take the issue. Read the proposal again."));
        }

        var links = await LinkNeedsAsync(
            userId, project, issue.Id, items, created.Select(one => one.Issue.Id).ToHashSet(), now, cancellationToken);
        Record(userId, issue, decided, created.Select(one => one.Issue.IssueKey), now);
        await db.SaveChangesAsync(cancellationToken);
        var view = await views.OfAsync(subject, cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        Count(decided.Count, criteria.SortRequested, created, links);
        LogAccepted(issue.Id, decided.Count, criteria.Added, created.Count, links);
        return new RefinementReply.Accepted(new RefinementAcceptResult(
            created.Select(one => new RefinementCreated(one.ItemId, one.Issue.IssueKey)).ToList(), criteria.Added, view));
    }

    /// <summary>
    /// Marks every item accepted, creating the issues of the proposed ones in filing order. A position is answered when the
    /// placement of that item was refused, and the transaction is then not to be committed.
    /// </summary>
    private async Task<(IReadOnlyList<CreatedChild> Created, int? RefusedAt)> DecideAsync(
        Guid userId,
        ProjectEntity project,
        RefinementSubject subject,
        IReadOnlyList<(int At, AcceptedItem Item)> accepted,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var created = new List<CreatedChild>();
        foreach (var (at, item) in accepted)
        {
            if (item.IsCriterion)
            {
                Decide(item, userId, now, null);
                continue;
            }

            var (row, inserted) = await CreateAsync(userId, project, subject, item, cancellationToken);
            if (row is null)
            {
                return (created, at);
            }

            Decide(item, userId, now, row.Id);
            if (inserted is { } fresh)
            {
                var level = subject.Catalogue.TypeRow(item.TypeId)!.Level;
                created.Add(new CreatedChild(item.Row.Id, row, level, fresh.SortRequested));
            }
        }

        return (created, null);
    }

    /// <summary>The metrics of an accept, once it has committed.</summary>
    private static void Count(int accepted, bool parentToSort, IReadOnlyList<CreatedChild> created, int links)
    {
        TrackerTelemetry.RefinementItemsAre(TrackerTelemetry.AcceptedItems, accepted);
        SortRequest.Count(parentToSort ? 1 : 0);
        foreach (var child in created)
        {
            IssueWriteService.CountCreated(child.Level, child.SortRequested);
        }

        for (var link = 0; link < links; link++)
        {
            IssueNeedService.CountAdded();
        }
    }

    /// <summary>
    /// The one membership lock first, so a cut of a release takes its turn, then the issue's row; and the issue read again, as it
    /// is now. False when it was deleted meanwhile.
    /// </summary>
    private async Task<bool> LockIssueAsync(IssueRow issue, CancellationToken cancellationToken)
    {
        var stacks = await db.ActiveStackIdsAsync(issue.ProjectId, cancellationToken);
        await db.HoldMembershipAsync(issue.StackId is { } own ? [.. stacks, own] : stacks, cancellationToken);
        await db.Database.ExecuteSqlAsync(
            $"SELECT id FROM issue WHERE id = {issue.Id} FOR NO KEY UPDATE", cancellationToken);
        await db.Entry(issue).ReloadAsync(cancellationToken);
        return issue.DeletedAt is null;
    }

    /// <summary>Every item ever proposed for the issue, locked: a filing or a rejection waits, then finds them decided.</summary>
    private async Task<IReadOnlyList<ItemRow>> LockItemsAsync(Guid issueId, CancellationToken cancellationToken)
    {
        await db.Database.ExecuteSqlAsync(
            $"SELECT id FROM refinement_item WHERE issue_id = {issueId} ORDER BY id FOR UPDATE", cancellationToken);
        return await db.Set<ItemRow>().Where(item => item.IssueId == issueId).ToListAsync(cancellationToken);
    }

    /// <summary>The answer when an item is not this issue's, was replaced or was rejected; else null.</summary>
    private static RefinementReply? Undecidable(IReadOnlyList<ItemRow> items, IReadOnlyList<AskedItem> asked)
    {
        var found = items.ToDictionary(item => item.Id);
        var foreign = new FieldErrors();
        foreach (var one in asked.Where(one => !found.ContainsKey(one.Sent.ItemId)))
        {
            foreign.Add($"items[{one.At}].itemId", "That is not an item of this issue.");
        }

        if (!foreign.IsEmpty)
        {
            return new RefinementReply.Invalid(foreign.ToDictionary());
        }

        var statuses = asked.Select(one => Enum.Parse<RefinementItemStatus>(found[one.Sent.ItemId].Status));
        return RefinementRules.Refusing(statuses, RefinementItemStatus.ACCEPTED) switch
        {
            RefinementItemStatus.SUPERSEDED => new RefinementReply.Superseded(),
            null => null,
            _ => new RefinementReply.AlreadyDecided(),
        };
    }

    /// <summary>The accepted criteria, added to the issue and saved, which sorts it again as any change to them does.</summary>
    private async Task<(int Added, bool SortRequested)> AppendCriteriaAsync(
        Guid userId, IssueRow issue, IReadOnlyList<AcceptedItem> accepted, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var texts = accepted.Where(item => item.IsCriterion).Select(item => item.Title).ToList();
        if (texts.Count == 0)
        {
            return (0, false);
        }

        issue.WriteCriteria(CriteriaColumn.Appended(CriteriaColumn.Parse(issue.AcceptanceCriteria), texts, ids), userId, now);
        var requested = SortRequest.Mark(
            issue, await db.ReleaseSlotAsync(issue.ReleaseId, cancellationToken), now, outbox);
        await outbox.RecordCoalescedAsync(OutboxEvents.IssuesChanged, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return (texts.Count, requested);
    }

    /// <summary>
    /// The child issue of one accepted item. Its key <c>refinement:{itemId}</c> makes a second one impossible: an issue already
    /// holding it is answered, with nothing inserted. A null row is a placement that was refused.
    /// </summary>
    private async Task<(IssueRow? Row, IssueInsert? Inserted)> CreateAsync(
        Guid userId,
        ProjectEntity project,
        RefinementSubject subject,
        AcceptedItem item,
        CancellationToken cancellationToken)
    {
        var intent = $"refinement:{item.Row.Id}";
        if (await db.ReplayAsync(project.Id, intent, cancellationToken) is { } already)
        {
            return (already, null);
        }

        var catalogue = subject.Catalogue;
        var type = catalogue.TypeRow(item.TypeId)!;
        var request = new IssueBody(
            project.Id, type.Id, item.Title, item.Description, subject.Issue.IssueKey, null, null, null, null, null, null,
            item.StackId, null, null, item.Criteria, null);
        var edit = ((IssueEdit.Outcome.Valid)IssueEdit.ValidateCreate(
            request, type, catalogue.TypeRow(subject.Issue.TypeId), ids)).Edit;
        var start = IssueWriteService.StartOf(catalogue, type, null, project.Id)!;
        var inserted = await issues.InsertAsync(
            project, userId, new NewIssue(request, edit, type, start.Id, subject.Issue.Id, intent), cancellationToken);
        return (inserted.Row, inserted);
    }

    private static void Decide(AcceptedItem item, Guid userId, DateTimeOffset now, Guid? createdIssueId) =>
        item.Row.Accept(userId, now, createdIssueId, RefinementColumns.ToJson(item.Needs), item.Edited);

    /// <summary>The needs this request makes linkable, added to the unit of work. Answers how many.</summary>
    private async Task<int> LinkNeedsAsync(
        Guid userId,
        ProjectEntity project,
        Guid parentId,
        IReadOnlyList<ItemRow> items,
        IReadOnlySet<Guid> created,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (created.Count == 0)
        {
            return 0;
        }

        var earlier = items.Select(item => item.CreatedIssueId).OfType<Guid>().ToList();
        var ends = await db.LiveIssues()
            .Where(issue => issue.ParentId == parentId || earlier.Contains(issue.Id))
            .ToDictionaryAsync(issue => issue.Id, cancellationToken);
        var links = RefinementAcceptRules.Links(items, ends, parentId, created);
        foreach (var (needing, needed) in links)
        {
            needs.Link(project, userId, needing, needed, now);
        }

        return links.Count;
    }

    private void Record(
        Guid userId, IssueRow issue, IReadOnlyList<AcceptedItem> accepted, IEnumerable<string> createdKeys, DateTimeOffset now) =>
        audit.Record(
            issue.ProjectId, userId, "issue.refinement_accepted", "issue", issue.Id,
            new JsonObject
            {
                ["key"] = issue.IssueKey,
                ["itemIds"] = new JsonArray([.. accepted.Select(item => JsonValue.Create(item.Row.Id))]),
                ["titles"] = new JsonArray([.. accepted.Select(item => JsonValue.Create(item.Title))]),
                ["created"] = new JsonArray([.. createdKeys.Select(createdKey => JsonValue.Create(createdKey))]),
            },
            now);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Accepted {Count} proposed item(s) of issue {IssueId}: {Criteria} criteria added, {Created} issues created, {Needs} needs linked")]
    private partial void LogAccepted(Guid issueId, int count, int criteria, int created, int needs);
}

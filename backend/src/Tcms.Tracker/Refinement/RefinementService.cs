using System.Diagnostics;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Issues;
using ItemRow = Tcms.Tracker.Persistence.RefinementItem;
using ProposalRow = Tcms.Tracker.Persistence.RefinementProposal;

namespace Tcms.Tracker.Refinement;

/// <summary>
/// An issue's proposal (plan 048): the read and the material, which cost visibility; filing, which costs <c>issue:write</c>
/// and takes a token; and rejecting, which takes a signed-in person besides. Accepting is
/// <c>RefinementAcceptService</c>'s.
/// </summary>
/// <remarks>
/// Two filings at once are told apart by <c>uq_refinement_proposal_round</c>: the loser reads again and files the round after,
/// which also supersedes what the winner added. A rejection changes only items that still wait, so a round filed beside it
/// cannot be overwritten.
/// </remarks>
internal sealed partial class RefinementService(
    TcmsDbContext db,
    ProjectScope scope,
    IProjectAccess access,
    RefinementViews views,
    RefinementMaterialReader materials,
    TrackerAudit audit,
    AfterCommit afterCommit,
    ITokenContext token,
    ICompanyContext companyContext,
    IIdGenerator ids,
    TimeProvider time,
    ILogger<RefinementService> logger)
{
    private const string WriteIssue = "issue:write";
    private const string RoundKey = "uq_refinement_proposal_round";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public async Task<RefinementReply> ReadAsync(Guid userId, string key, CancellationToken cancellationToken) =>
        await VisibleAsync(userId, key, cancellationToken) is { } subject
            ? new RefinementReply.Read(await views.OfAsync(subject, cancellationToken))
            : new RefinementReply.NotFound();

    public async Task<RefinementReply> MaterialAsync(Guid userId, string key, CancellationToken cancellationToken) =>
        await VisibleAsync(userId, key, cancellationToken) is { } subject
            ? new RefinementReply.Material(await materials.ReadAsync(subject, cancellationToken))
            : new RefinementReply.NotFound();

    public async Task<RefinementReply> ProposeAsync(
        Guid userId, string key, RefinementInput? body, CancellationToken cancellationToken)
    {
        if (await VisibleAsync(userId, key, cancellationToken) is not { } subject)
        {
            return new RefinementReply.NotFound();
        }

        if (!await access.CanDoAsync(userId, subject.Issue.ProjectId, WriteIssue, cancellationToken))
        {
            return new RefinementReply.Forbidden();
        }

        using var activity = TrackerTelemetry.Source.StartActivity(TrackerTelemetry.RefinementProposeSpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, CompanyId);
        activity?.SetTag(TelemetryAttributes.ProjectId, subject.Issue.ProjectId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        try
        {
            var reply = await CheckedFilingAsync(userId, subject, body, cancellationToken);
            activity?.SetTag(TelemetryAttributes.Outcome, reply.Name);
            return reply;
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            activity.Failed(failure);
            throw;
        }
    }

    public async Task<RefinementReply> RejectAsync(
        Guid userId, string key, RefinementRejectInput? body, CancellationToken cancellationToken)
    {
        if (await VisibleAsync(userId, key, cancellationToken) is not { } subject)
        {
            return new RefinementReply.NotFound();
        }

        if (token.Token is not null)
        {
            return new RefinementReply.PersonRequired();
        }

        if (!await access.CanDoAsync(userId, subject.Issue.ProjectId, WriteIssue, cancellationToken))
        {
            return new RefinementReply.Forbidden();
        }

        if (body?.ItemIds is not { Count: >= 1 and <= RefinementRules.MaxDecided } named)
        {
            return new RefinementReply.Invalid(
                FieldErrors.One("itemIds", $"Name between 1 and {RefinementRules.MaxDecided} items."));
        }

        while (true)
        {
            if (await RejectOnceAsync(userId, subject, named, cancellationToken) is { } reply)
            {
                return reply;
            }
        }
    }

    /// <summary>Null when the key names nothing or its project is not reachable, which answer alike.</summary>
    private async Task<RefinementSubject?> VisibleAsync(Guid userId, string key, CancellationToken cancellationToken) =>
        await db.LiveIssues().AsNoTracking().SingleOrDefaultAsync(issue => issue.IssueKey == key, cancellationToken) is { } issue
        && await scope.VisibleAsync(userId, issue.ProjectId, cancellationToken) is not null
            ? await RefinementSubject.LoadAsync(db, issue, cancellationToken)
            : null;

    private async Task<RefinementReply> CheckedFilingAsync(
        Guid userId, RefinementSubject subject, RefinementInput? body, CancellationToken cancellationToken)
    {
        if (subject.Refusal is { } blocked)
        {
            return blocked;
        }

        if (!RefinementRules.TryReadFiling(body, out var filing, out var refused))
        {
            return new RefinementReply.Invalid(refused);
        }

        try
        {
            return await FileAsync(userId, subject, filing, cancellationToken);
        }
        catch (DbUpdateException race) when (race.InnerException is PostgresException { ConstraintName: RoundKey })
        {
            db.ChangeTracker.Clear();
            return await FileAsync(userId, subject, filing, cancellationToken);
        }
    }

    /// <summary>
    /// The last round's number is read before anything else is: a round committed after that read takes the same number as
    /// this one, and this one starts again.
    /// </summary>
    private async Task<RefinementReply> FileAsync(
        Guid userId, RefinementSubject subject, FilingContent filing, CancellationToken cancellationToken)
    {
        var issue = subject.Issue;
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var last = await db.Set<ProposalRow>()
            .Where(proposal => proposal.IssueId == issue.Id)
            .MaxAsync(proposal => (int?)proposal.Round, cancellationToken) ?? 0;
        var plan = RefinementRules.Plan(filing, await FactsAsync(subject, cancellationToken));
        var skipped = plan.Outcomes.Count - plan.Items.Count;
        if (!plan.Stores)
        {
            CountFiled(0, skipped, 0);
            LogNothingStored(issue.Id, skipped);
            return new RefinementReply.Filed(new RefinementOutcome(plan.Outcomes, null, null));
        }

        var superseded = plan.Supersedes ? await SupersedeAsync(issue.Id, cancellationToken) : 0;
        var proposal = Add(userId, subject, last + 1, plan);
        await db.SaveChangesAsync(cancellationToken);
        var (proposalId, round, added) = (proposal.Id, proposal.Round, plan.Items.Count);
        await afterCommit.RunAsync(
            db,
            _ =>
            {
                CountFiled(added, skipped, superseded);
                LogFiled(proposalId, round, issue.Id, added, skipped, superseded);
                return Task.CompletedTask;
            },
            cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new RefinementReply.Filed(new RefinementOutcome(plan.Outcomes, proposalId, round));
    }

    private async Task<FilingFacts> FactsAsync(RefinementSubject subject, CancellationToken cancellationToken)
    {
        var issue = subject.Issue;
        var rejected = await db.Set<ItemRow>().AsNoTracking()
            .Where(item => item.IssueId == issue.Id && item.Status == nameof(RefinementItemStatus.REJECTED))
            .Select(item => new { item.Kind, item.Title })
            .ToListAsync(cancellationToken);
        var children = await db.LiveChildrenAsync(issue.Id, cancellationToken);
        return new FilingFacts(
            subject.ChildTypes(),
            await db.RefinementStacksAsync(issue.ProjectId, cancellationToken),
            CriteriaColumn.Parse(issue.AcceptanceCriteria).Select(criterion => criterion.Text).ToList(),
            children.Select(child => new LiveChild(child.IssueKey, child.Title, child.StackId)).ToList(),
            rejected.Select(item => new RejectedText(ContractEnum.Parse<RefinementItemKind>(item.Kind), item.Title)).ToList());
    }

    private Task<int> SupersedeAsync(Guid issueId, CancellationToken cancellationToken) =>
        db.Set<ItemRow>()
            .Where(item => item.IssueId == issueId && item.Status == nameof(RefinementItemStatus.PENDING))
            .ExecuteUpdateAsync(
                set => set.SetProperty(item => item.Status, nameof(RefinementItemStatus.SUPERSEDED)), cancellationToken);

    /// <summary>The round, its items and its history entry, added to the unit of work.</summary>
    private ProposalRow Add(Guid userId, RefinementSubject subject, int round, FilingPlan plan)
    {
        var issue = subject.Issue;
        var now = time.GetUtcNow();
        var proposal = ProposalRow.File(
            ids.NewId(), CompanyId, issue.ProjectId, issue.Id, round, plan.Summary, RefinementColumns.ToJson(plan.Questions),
            userId, token.Token?.TokenId, now);
        db.Add(proposal);
        var itemIds = plan.Items.Select(_ => ids.NewId()).ToList();
        db.AddRange(plan.Items.Select((item, position) => ItemRow.Propose(
            itemIds[position], CompanyId, proposal.Id, issue.Id, item.Kind, position, item.Title, item.Description, item.TypeId,
            item.StackId, RefinementColumns.ToJson(item.Criteria),
            RefinementColumns.ToJson(item.Needs
                .Select(need => new StoredNeed(need.Item is { } at ? itemIds[at] : null, need.IssueKey))
                .ToList()))));
        audit.Record(
            issue.ProjectId, userId, "issue.refinement_proposed", "issue", issue.Id,
            new JsonObject
            {
                ["key"] = issue.IssueKey,
                ["proposalId"] = proposal.Id,
                ["round"] = round,
                ["titles"] = new JsonArray([.. plan.Items.Select(item => JsonValue.Create(item.Title))]),
                ["questions"] = plan.Questions.Count,
            },
            now);
        return proposal;
    }

    /// <summary>
    /// Null when an item stopped waiting between the read and the write: the caller reads them again. An item never starts
    /// waiting a second time, so each pass has fewer to reject than the one before.
    /// </summary>
    private async Task<RefinementReply?> RejectOnceAsync(
        Guid userId, RefinementSubject subject, IReadOnlyList<Guid> named, CancellationToken cancellationToken)
    {
        var issue = subject.Issue;
        var found = await db.Set<ItemRow>().AsNoTracking()
            .Where(item => item.IssueId == issue.Id && named.Contains(item.Id))
            .ToDictionaryAsync(item => item.Id, cancellationToken);
        var foreign = new FieldErrors();
        foreach (var (id, at) in named.Select((id, at) => (id, at)))
        {
            if (!found.ContainsKey(id))
            {
                foreign.Add($"itemIds[{at}]", "That is not an item of this issue.");
            }
        }

        if (!foreign.IsEmpty)
        {
            return new RefinementReply.Invalid(foreign.ToDictionary());
        }

        var statuses = named.Select(id => Enum.Parse<RefinementItemStatus>(found[id].Status));
        switch (RefinementRules.Refusing(statuses, RefinementItemStatus.REJECTED))
        {
            case RefinementItemStatus.SUPERSEDED:
                return new RefinementReply.Superseded();
            case not null:
                return new RefinementReply.AlreadyDecided();
        }

        var waiting = named.Distinct()
            .Where(id => found[id].Status == nameof(RefinementItemStatus.PENDING))
            .ToList();
        if (waiting.Count > 0)
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            var now = time.GetUtcNow();
            if (await MarkRejectedAsync(userId, waiting, now.UtcDateTime, cancellationToken) != waiting.Count)
            {
                return null;
            }

            audit.Record(
                issue.ProjectId, userId, "issue.refinement_rejected", "issue", issue.Id,
                new JsonObject
                {
                    ["key"] = issue.IssueKey,
                    ["itemIds"] = new JsonArray([.. waiting.Select(id => JsonValue.Create(id))]),
                    ["titles"] = new JsonArray([.. waiting.Select(id => JsonValue.Create(found[id].Title))]),
                },
                now);
            await db.SaveChangesAsync(cancellationToken);
            var count = waiting.Count;
            await afterCommit.RunAsync(
                db,
                _ =>
                {
                    TrackerTelemetry.RefinementItemsAre(TrackerTelemetry.RejectedItems, count);
                    LogRejected(count, issue.Id);
                    return Task.CompletedTask;
                },
                cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        return new RefinementReply.Read(await views.OfAsync(subject, cancellationToken));
    }

    private Task<int> MarkRejectedAsync(
        Guid userId, IReadOnlyList<Guid> waiting, DateTime now, CancellationToken cancellationToken) =>
        db.Set<ItemRow>()
            .Where(item => waiting.Contains(item.Id) && item.Status == nameof(RefinementItemStatus.PENDING))
            .ExecuteUpdateAsync(
                set => set
                    .SetProperty(item => item.Status, nameof(RefinementItemStatus.REJECTED))
                    .SetProperty(item => item.DecidedAt, now)
                    .SetProperty(item => item.DecidedBy, userId),
                cancellationToken);

    private static void CountFiled(int added, int skipped, int superseded)
    {
        TrackerTelemetry.RefinementItemsAre(TrackerTelemetry.ProposedItems, added);
        TrackerTelemetry.RefinementItemsAre(TrackerTelemetry.SkippedItems, skipped);
        TrackerTelemetry.RefinementItemsAre(TrackerTelemetry.SupersededItems, superseded);
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Filed proposal {ProposalId}, round {Round}, for issue {IssueId}: {Added} added, {Skipped} skipped, {Superseded} superseded")]
    private partial void LogFiled(Guid proposalId, int round, Guid issueId, int added, int skipped, int superseded);

    [LoggerMessage(
        Level = LogLevel.Information, Message = "Stored nothing of a filing for issue {IssueId}: {Skipped} skipped, no question")]
    private partial void LogNothingStored(Guid issueId, int skipped);

    [LoggerMessage(Level = LogLevel.Information, Message = "Rejected {Count} proposed item(s) of issue {IssueId}")]
    private partial void LogRejected(int count, Guid issueId);
}

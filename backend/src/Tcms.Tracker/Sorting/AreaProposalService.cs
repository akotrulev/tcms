using System.Diagnostics;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Issues;
using Tcms.Tracker.Releases.Packs;
using AuditEventEntity = Tcms.Tenancy.Persistence.AuditEvent;
using IssueRow = Tcms.Tracker.Persistence.Issue;
using ProjectEntity = Tcms.Project.Persistence.Project;

namespace Tcms.Tracker.Sorting;

/// <summary>
/// Plan 040's proposed areas. A proposal is a name on the issues carrying it, grouped without case. Deciding one is a
/// Manager's act, and the new value goes through <c>Tcms.Project</c>'s own write, so its permission and name rules apply.
/// </summary>
internal sealed class AreaProposalService(
    TcmsDbContext db,
    ProjectScope scope,
    IProjectClassification classification,
    IClassificationValueWriteService values,
    PackWriteRequests packs,
    IOutbox outbox,
    ICompanyContext companyContext,
    ITokenContext token,
    TimeProvider time,
    IIdGenerator ids)
{
    private const string Read = "project:read";
    private const string Settings = "project:settings";
    private const string AreaKey = "area";
    private const int MaxName = 100;
    private const int ListedKeys = 20;

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    /// <summary>Newest first: the group holding the most recently filed issue leads.</summary>
    public async Task<SortingReply<IReadOnlyList<AreaProposal>>> ListAsync(
        Guid userId, Guid projectId, CancellationToken cancellationToken) =>
        await scope.GateAsync(userId, projectId, Read, cancellationToken) switch
        {
            TrackerGate<ProjectEntity>.Allowed => new SortingReply<IReadOnlyList<AreaProposal>>.Ok(
                Grouped(await Carrying(projectId).AsNoTracking().ToListAsync(cancellationToken))),
            TrackerGate<ProjectEntity>.Denied => new SortingReply<IReadOnlyList<AreaProposal>>.Forbidden(),
            _ => new SortingReply<IReadOnlyList<AreaProposal>>.NotFound(),
        };

    public Task<SortingReply<ClassificationValue>> AcceptAsync(
        Guid userId, Guid projectId, AreaProposalDecision decision, CancellationToken cancellationToken) =>
        DecideAsync<ClassificationValue>(userId, projectId, "accept", decision.Name, async (project, carrying) =>
        {
            var newName = string.IsNullOrWhiteSpace(decision.NewName) ? null : decision.NewName.Trim();
            if (decision.AreaId is not null && newName is not null)
            {
                return Invalid("newName", "Choose an existing area or a new name, not both.");
            }

            var areas = (await classification.VocabularyAsync(project.Id, cancellationToken))
                .Single(dimension => dimension.Key == AreaKey);
            var name = newName ?? carrying[0].ProposedArea!;
            var area = decision.AreaId is { } chosen
                ? areas.Values.FirstOrDefault(value => value.Id == chosen)
                : areas.Values.FirstOrDefault(value => string.Equals(value.Name, name, StringComparison.OrdinalIgnoreCase));
            if (area is null)
            {
                if (decision.AreaId is not null)
                {
                    return Invalid("areaId", "Choose one of this project's areas.");
                }

                var written = await values.CreateAsync(
                    userId, project.Id, new ClassificationValueBody(areas.Id, name, null, null), cancellationToken);
                switch (written)
                {
                    case ClassificationWrite.Created created:
                        area = created.View;
                        break;
                    case ClassificationWrite.Invalid invalid:
                        return new SortingReply<ClassificationValue>.Invalid(invalid.Errors);
                    case ClassificationWrite.Forbidden:
                        return new SortingReply<ClassificationValue>.Forbidden();
                    default:
                        return new SortingReply<ClassificationValue>.NotFound();
                }
            }

            var now = time.GetUtcNow();
            foreach (var issue in carrying)
            {
                issue.AcceptProposedArea(area.Id, userId, now);
                Audit(
                    project, userId, issue, "issue.area_proposal_accepted",
                    new JsonObject { ["key"] = issue.IssueKey, ["area"] = area.Name }, now);
            }

            await db.SaveChangesAsync(cancellationToken);
            await packs.AreaChangedAsync(carrying, cancellationToken);
            return new SortingReply<ClassificationValue>.Ok(area);
        }, cancellationToken);

    public Task<SortingReply<bool>> DismissAsync(
        Guid userId, Guid projectId, AreaProposalDismissal dismissal, CancellationToken cancellationToken) =>
        DecideAsync<bool>(userId, projectId, "dismiss", dismissal.Name, (project, carrying) =>
        {
            var now = time.GetUtcNow();
            foreach (var issue in carrying)
            {
                var proposed = issue.ProposedArea;
                issue.DismissProposedArea(userId, now);
                Audit(
                    project, userId, issue, "issue.area_proposal_dismissed",
                    new JsonObject { ["key"] = issue.IssueKey, ["proposedArea"] = proposed }, now);
            }

            return Task.FromResult<SortingReply<bool>>(new SortingReply<bool>.Ok(true));
        }, cancellationToken);

    internal static IReadOnlyList<AreaProposal> Grouped(IReadOnlyList<IssueRow> carrying) =>
    [
        .. carrying.GroupBy(issue => issue.ProposedArea!, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.OrderBy(issue => issue.KeySeq).ToList())
            .OrderByDescending(group => group[^1].KeySeq)
            .Select(group => new AreaProposal(
                group.Count, [.. group.Take(ListedKeys).Select(issue => issue.IssueKey)], group[0].ProposedArea!)),
    ];

    private IQueryable<IssueRow> Carrying(Guid projectId) =>
        db.LiveIssues().Where(issue => issue.ProjectId == projectId && issue.ProposedArea != null);

    /// <summary>
    /// The gate, then in one transaction the issues carrying the name, locked: none is a 404. <paramref name="decide"/>'s
    /// changes commit only when it answers with a success.
    /// </summary>
    private async Task<SortingReply<T>> DecideAsync<T>(
        Guid userId,
        Guid projectId,
        string operation,
        string? name,
        Func<ProjectEntity, IReadOnlyList<IssueRow>, Task<SortingReply<T>>> decide,
        CancellationToken cancellationToken)
    {
        using var activity = TrackerTelemetry.Source.StartActivity(TrackerTelemetry.AreaProposalSpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, CompanyId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        activity?.SetTag(TelemetryAttributes.ProjectId, projectId);
        activity?.SetTag(TrackerTelemetry.OperationTag, operation);
        try
        {
            var reply = await scope.GateAsync(userId, projectId, Settings, cancellationToken) switch
            {
                TrackerGate<ProjectEntity>.Allowed allowed => await OnCarryingAsync(allowed.Value, name?.Trim(), decide, cancellationToken),
                TrackerGate<ProjectEntity>.Denied => new SortingReply<T>.Forbidden(),
                _ => new SortingReply<T>.NotFound(),
            };
            activity?.SetTag(TelemetryAttributes.Outcome, reply.GetType().Name);
            return reply;
        }
        catch (Exception failure)
        {
            activity.Failed(failure);
            throw;
        }
    }

    private async Task<SortingReply<T>> OnCarryingAsync<T>(
        ProjectEntity project,
        string? name,
        Func<ProjectEntity, IReadOnlyList<IssueRow>, Task<SortingReply<T>>> decide,
        CancellationToken cancellationToken)
    {
        if (name is not { Length: >= 1 and <= MaxName })
        {
            return new SortingReply<T>.Invalid(FieldErrors.One("name", $"Name the proposal, in 1 to {MaxName} characters."));
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.LockIssuesAsync(
            await Carrying(project.Id).Select(issue => issue.Id).ToListAsync(cancellationToken), cancellationToken);
        var carrying = (await Carrying(project.Id).OrderBy(issue => issue.KeySeq).ToListAsync(cancellationToken))
            .Where(issue => string.Equals(issue.ProposedArea, name, StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (carrying.Count == 0)
        {
            return new SortingReply<T>.NotFound();
        }

        var reply = await decide(project, carrying);
        if (reply is SortingReply<T>.Ok)
        {
            await outbox.RecordCoalescedAsync(OutboxEvents.IssuesChanged, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        return reply;
    }

    private static SortingReply<ClassificationValue> Invalid(string field, string message) =>
        new SortingReply<ClassificationValue>.Invalid(FieldErrors.One(field, message));

    private void Audit(ProjectEntity project, Guid userId, IssueRow issue, string action, JsonObject changes, DateTimeOffset now) =>
        db.Add(AuditEventEntity.Record(
            ids.NewId(), CompanyId, project.Id, userId, token.Token?.TokenId, action, "issue", [issue.Id], changes.ToJsonString(), now));
}

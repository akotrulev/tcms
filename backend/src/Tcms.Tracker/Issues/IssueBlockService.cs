using System.Diagnostics;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using IssueRow = Tcms.Tracker.Persistence.Issue;
using ProjectEntity = Tcms.Project.Persistence.Project;

namespace Tcms.Tracker.Issues;

/// <summary>
/// Plan 037's Blocked mark: a reason on a card that keeps its column. It is written by one conditional statement, not through the
/// row's <c>lock_version</c>, so two people blocking at once both succeed and the last reason stays (their history entries both
/// stay too). The statement also holds the issue to the status it was judged in, so a move into Done cannot interleave. Gated
/// by <c>issue:write</c>, the gate before the payload.
/// </summary>
internal sealed class IssueBlockService(
    TcmsDbContext db,
    ProjectScope scope,
    IssueViews views,
    TrackerAudit audit,
    IOutbox outbox,
    ICompanyContext companyContext,
    TimeProvider time) : IIssueBlockService
{
    public const int MaxReason = 500;

    private const string WriteIssue = "issue:write";
    public const string IssueDoneType = "issue-done";

    private const string IssueDoneDetail =
        "This issue is done, and finished work is not blocked. Reopen it first if it cannot go on.";

    public Task<IssueWrite> BlockAsync(Guid userId, string key, string? reason, CancellationToken cancellationToken) =>
        TracedAsync(userId, key, (project, issue) => ApplyBlockAsync(userId, project, issue, reason, cancellationToken), cancellationToken);

    public Task<IssueWrite> UnblockAsync(Guid userId, string key, CancellationToken cancellationToken) =>
        TracedAsync(userId, key, (project, issue) => ApplyUnblockAsync(userId, project, issue, cancellationToken), cancellationToken);

    /// <summary>The reason a block carries, trimmed, or the field error that refuses it.</summary>
    internal static (string? Reason, IReadOnlyDictionary<string, IReadOnlyList<string>>? Errors) ReasonOf(string? sent)
    {
        var reason = sent?.Trim();
        return string.IsNullOrEmpty(reason)
            ? (null, FieldErrors.One("reason", "Say why this is blocked, so somebody else can clear it."))
            : reason.Length > MaxReason
                ? (null, FieldErrors.One("reason", $"Keep the reason to {MaxReason} characters or fewer."))
                : (reason, null);
    }

    private async Task<IssueWrite> ApplyBlockAsync(
        Guid userId, ProjectEntity project, IssueRow issue, string? sent, CancellationToken cancellationToken)
    {
        var (reason, errors) = ReasonOf(sent);
        if (reason is null)
        {
            return new IssueWrite.Invalid(errors!);
        }

        var catalogue = await IssueCatalogue.LoadAsync(db, [project.Id], cancellationToken);
        if (IssueCatalogue.KindOf(catalogue.Statuses[issue.StatusId]) == IssueStatusKind.DONE)
        {
            return new IssueWrite.Refused(IssueDoneType, IssueDoneDetail);
        }

        var now = time.GetUtcNow();
        var statusId = issue.StatusId;
        await using var transaction = await WriteTransaction.BeginAsync(db, cancellationToken);
        var changed = await db.LiveIssues()
            .Where(row => row.Id == issue.Id && row.StatusId == statusId)
            .ExecuteUpdateAsync(
                set => set
                    .SetProperty(row => row.BlockedAt, (DateTime?)now.UtcDateTime)
                    .SetProperty(row => row.BlockedReason, reason)
                    .SetProperty(row => row.BlockedBy, (Guid?)userId)
                    .SetProperty(row => row.UpdatedAt, now.UtcDateTime)
                    .SetProperty(row => row.UpdatedBy, (Guid?)userId)
                    .SetProperty(row => row.LockVersion, row => row.LockVersion + 1),
                cancellationToken);
        if (changed == 0)
        {
            return new IssueWrite.Stale();
        }

        await outbox.RecordCoalescedAsync(OutboxEvents.IssuesChanged, cancellationToken);
        audit.Record(
            project.Id, userId, "issue.blocked", "issue", issue.Id,
            new JsonObject { ["key"] = issue.IssueKey, ["reason"] = reason }, now);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        Count("block");
        return await ViewAsync(userId, project, issue, cancellationToken);
    }

    private async Task<IssueWrite> ApplyUnblockAsync(
        Guid userId, ProjectEntity project, IssueRow issue, CancellationToken cancellationToken)
    {
        if (issue.BlockedAt is null)
        {
            return await ViewAsync(userId, project, issue, cancellationToken);
        }

        var now = time.GetUtcNow();
        await using var transaction = await WriteTransaction.BeginAsync(db, cancellationToken);
        var changed = await db.LiveIssues()
            .Where(row => row.Id == issue.Id && row.BlockedAt != null)
            .ExecuteUpdateAsync(
                set => set
                    .SetProperty(row => row.BlockedAt, (DateTime?)null)
                    .SetProperty(row => row.BlockedReason, (string?)null)
                    .SetProperty(row => row.BlockedBy, (Guid?)null)
                    .SetProperty(row => row.UpdatedAt, now.UtcDateTime)
                    .SetProperty(row => row.UpdatedBy, (Guid?)userId)
                    .SetProperty(row => row.LockVersion, row => row.LockVersion + 1),
                cancellationToken);
        if (changed > 0)
        {
            await outbox.RecordCoalescedAsync(OutboxEvents.IssuesChanged, cancellationToken);
            audit.Record(
                project.Id, userId, "issue.unblocked", "issue", issue.Id,
                new JsonObject { ["key"] = issue.IssueKey, ["cause"] = "unblock" }, now);
            await db.SaveChangesAsync(cancellationToken);
            Count("unblock");
        }

        await transaction.CommitAsync(cancellationToken);
        return await ViewAsync(userId, project, issue, cancellationToken);
    }

    /// <summary>The issue as the statements left it: the row is read again, because they bypassed the tracked copy.</summary>
    private async Task<IssueWrite> ViewAsync(Guid userId, ProjectEntity project, IssueRow issue, CancellationToken cancellationToken)
    {
        await db.Entry(issue).ReloadAsync(cancellationToken);
        return new IssueWrite.Updated(await views.ViewOfAsync(userId, issue, project, cancellationToken));
    }

    private async Task<IssueWrite> TracedAsync(
        Guid userId, string key, Func<ProjectEntity, IssueRow, Task<IssueWrite>> write, CancellationToken cancellationToken)
    {
        using var activity = TrackerTelemetry.Source.StartActivity(TrackerTelemetry.IssueBlockSpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, companyContext.CompanyId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        try
        {
            var outcome = await OnIssueAsync(userId, key, write, activity, cancellationToken);
            activity?.SetTag(TelemetryAttributes.Outcome, outcome.Name);
            return outcome;
        }
        catch (Exception failure)
        {
            activity.Failed(failure);
            throw;
        }
    }

    /// <summary>The key names no project, so the issue is read first and its own project is what the permission is asked of.</summary>
    private async Task<IssueWrite> OnIssueAsync(
        Guid userId,
        string key,
        Func<ProjectEntity, IssueRow, Task<IssueWrite>> write,
        Activity? activity,
        CancellationToken cancellationToken)
    {
        if (await db.LiveByKeyAsync(key, cancellationToken) is not { } issue)
        {
            return new IssueWrite.NotFound();
        }

        activity?.SetTag(TelemetryAttributes.ProjectId, issue.ProjectId);
        return await scope.GateAsync(userId, issue.ProjectId, WriteIssue, cancellationToken) switch
        {
            TrackerGate<ProjectEntity>.Allowed allowed => await write(allowed.Value, issue),
            TrackerGate<ProjectEntity>.Denied => new IssueWrite.Forbidden(),
            _ => new IssueWrite.NotFound(),
        };
    }

    private static void Count(string change) =>
        TrackerTelemetry.IssueBlocks.Add(1, new KeyValuePair<string, object?>("change", change));
}

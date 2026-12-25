using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Releases.Cases;
using Tcms.Tracker.Releases.Proof;
using ReleaseRow = Tcms.Tracker.Persistence.Release;

namespace Tcms.Tracker.Releases.Changes;

/// <summary>
/// What changed in a release since the previous working day (plan 051), from the issues' history and the results recorded
/// for it, read with <c>project:read</c>. Reading records nothing.
/// </summary>
internal sealed class ReleaseChangesService(
    TcmsDbContext db,
    ReleaseProofService proofs,
    IPeopleDirectory people,
    ICompanyContext companyContext,
    TimeProvider time)
{
    private const int MaxItems = 100;

    /// <summary>
    /// The history rows of the window that name the release, the blocks and unblocks, and a pull request's moves, which carry
    /// their placement. A deleted issue says nothing.
    /// </summary>
    private const string HistorySql = """
        SELECT i.id AS "IssueId", i.issue_key AS "IssueKey", i.key_seq AS "KeySeq", i.title AS "Title",
               a.action AS "Action", a.occurred_at AS "At",
               (a.changes->>'releaseId')::uuid AS "ReleaseId",
               (a.changes->>'previousReleaseId')::uuid AS "PreviousReleaseId",
               (a.changes->>'included')::boolean AS "Included",
               a.action = 'issue.moved' AND EXISTS (
                   SELECT 1 FROM issue_status s
                    WHERE s.project_id = a.project_id AND s.name = a.changes->>'from' AND s.kind = 'DONE') AS "FromDone",
               a.action = 'issue.moved' AND COALESCE((
                   SELECT e.changes->>'releaseId' = @release::text
                     FROM audit_event e
                    WHERE e.target_type = 'issue'
                      AND e.target_ids @> ARRAY[i.id]
                      AND e.occurred_at < a.occurred_at
                      AND (e.changes->>'releaseId' = @release::text OR e.changes->>'previousReleaseId' = @release::text)
                    ORDER BY e.occurred_at DESC, e.id DESC
                    LIMIT 1), false) AS "AlreadyTargeted",
               a.actor_user_id AS "UserId", a.actor_token_id AS "TokenId", u.kind AS "UserKind",
               t.purpose AS "TokenPurpose", t.role_id AS "TokenRoleId"
          FROM audit_event a
          JOIN issue i ON i.id = a.target_ids[1] AND i.deleted_at IS NULL
          LEFT JOIN app_user  u ON u.id = a.actor_user_id
          LEFT JOIN api_token t ON t.id = a.actor_token_id
         WHERE a.project_id = @project
           AND a.target_type = 'issue'
           AND a.occurred_at >= @from AND a.occurred_at <= @to
           AND (a.action IN ('issue.blocked', 'issue.unblocked')
                OR (a.action IN ('issue.release_targeted', 'issue.release_held_back', 'issue.carried_over', 'issue.release_left',
                                 'issue.release_included', 'issue.release_excluded')
                    AND (a.changes->>'releaseId' = @release::text OR a.changes->>'previousReleaseId' = @release::text))
                OR (a.action = 'issue.moved' AND a.actor_user_id IS NULL AND a.changes->>'releaseId' = @release::text))
        """;

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    /// <summary>Null when there is no such release or the caller may not read its project.</summary>
    public async Task<ReleaseChanges?> ReadAsync(Guid userId, Guid releaseId, CancellationToken cancellationToken)
    {
        using var activity = TrackerTelemetry.Source.StartActivity(TrackerTelemetry.ReleaseChangesSpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, CompanyId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        activity?.SetTag(TrackerTelemetry.ReleaseTag, releaseId);
        try
        {
            if (await proofs.ReadableAsync(userId, releaseId, cancellationToken) is not { } release)
            {
                return null;
            }

            activity?.SetTag(TelemetryAttributes.ProjectId, release.ProjectId);
            return await ViewAsync(release, cancellationToken);
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            activity.Failed(failure);
            throw;
        }
    }

    private async Task<ReleaseChanges> ViewAsync(ReleaseRow release, CancellationToken cancellationToken)
    {
        var to = time.GetUtcNow();
        var from = WorkingDays.StartOfPrevious(to);
        var proven = await proofs.ProveAsync(
            release, await proofs.StackNameAsync(release, cancellationToken), cancellationToken);
        var counted = proven.Issues.Select(issue => issue.Issue.Id).ToHashSet();
        var history = await HistoryAsync(release, from, to, cancellationToken);
        var results = ResultsSince(proven, from, to);
        var testers = await TestersAsync(results.Select(result => result.Execution.ExecutionId).ToArray(), cancellationToken);

        var items = ChangeRules.IssueChanges(history, release.Id, counted)
            .Select(change => new Item(
                change.Kind,
                Instant.Of(change.Row.At),
                change.Row.KeySeq,
                change.Row.IssueKey,
                null,
                change.Row.Title,
                change.Row.UserId,
                ChangeRules.ActorKindOf(
                    change.Row.UserId, change.Row.TokenId, change.Row.UserKind, change.Row.TokenPurpose,
                    change.Row.TokenRoleId, HomeActorKind.PULL_REQUEST)))
            .Concat(results.Select(result => ItemOf(result, testers.GetValueOrDefault(result.Execution.ExecutionId))))
            .OrderByDescending(item => item.At)
            .ThenBy(item => item.KeySeq)
            .ThenBy(item => item.Kind)
            .ThenBy(item => item.CaseKey, StringComparer.Ordinal)
            .ToList();
        var shown = items.Take(MaxItems).ToList();
        var known = await people.ResolveAsync(
            CompanyId, shown.Select(item => item.UserId).OfType<Guid>().ToHashSet(), cancellationToken);
        return new ReleaseChanges(
            from: from,
            items: shown.Select(item => ViewOf(item, known)).ToList(),
            to: to,
            total: items.Count);
    }

    private async Task<List<AuditChange>> HistoryAsync(
        ReleaseRow release, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken) =>
        await db.Database.SqlQueryRaw<AuditChange>(
            HistorySql,
            new NpgsqlParameter<Guid>("project", release.ProjectId),
            new NpgsqlParameter<Guid>("release", release.Id),
            new NpgsqlParameter<DateTimeOffset>("from", from),
            new NpgsqlParameter<DateTimeOffset>("to", to)).ToListAsync(cancellationToken);

    /// <summary>
    /// One per case that passed or failed: its newest result for the release, when that is in the window, under the first
    /// counted issue by number that links it. A result older than the issue's last change still happened.
    /// </summary>
    private static List<CaseResult> ResultsSince(ProvenRelease proven, DateTimeOffset from, DateTimeOffset to) =>
        proven.Issues
            .OrderBy(issue => issue.Issue.KeySeq)
            .SelectMany(issue => issue.Cases.Select(item => (Issue: issue, Case: item)))
            .DistinctBy(linked => linked.Case.Case.Id)
            .Where(linked => linked.Case.Result is { } result
                && Instant.Of(result.ExecutedAt) >= from && Instant.Of(result.ExecutedAt) <= to
                && CaseResultRules.KindOf(result) is StatusKind.PASSED or StatusKind.FAILED)
            .Select(linked => new CaseResult(linked.Issue, linked.Case.Case, linked.Case.Result!))
            .ToList();

    private static Item ItemOf(CaseResult result, Tester? tester) =>
        new(
            CaseResultRules.KindOf(result.Execution) == StatusKind.FAILED
                ? ReleaseChangeKind.CASE_FAILED
                : ReleaseChangeKind.CASE_PASSED,
            Instant.Of(result.Execution.ExecutedAt),
            result.Issue.Issue.KeySeq,
            result.Issue.Row.Key,
            result.Case.Key,
            result.Case.Title,
            result.Execution.ExecutedBy,
            ChangeRules.ActorKindOf(
                result.Execution.ExecutedBy, tester?.TokenId, tester?.UserKind, tester?.TokenPurpose, tester?.TokenRoleId,
                HomeActorKind.PERSON));

    private async Task<IReadOnlyDictionary<Guid, Tester>> TestersAsync(
        Guid[] executionIds, CancellationToken cancellationToken)
    {
        if (executionIds.Length == 0)
        {
            return new Dictionary<Guid, Tester>();
        }

        var rows = await db.Database.SqlQuery<Tester>(
            $"""
            SELECT e.id AS "ExecutionId", e.executed_by_token AS "TokenId", u.kind AS "UserKind", t.purpose AS "TokenPurpose",
                   t.role_id AS "TokenRoleId"
              FROM test_execution e
              LEFT JOIN app_user  u ON u.id = e.executed_by
              LEFT JOIN api_token t ON t.id = e.executed_by_token
             WHERE e.id = ANY({executionIds})
            """).ToListAsync(cancellationToken);
        return rows.ToDictionary(row => row.ExecutionId);
    }

    private static ReleaseChange ViewOf(Item item, IReadOnlyDictionary<Guid, UserRef> known) =>
        new(
            at: item.At,
            by: new HomeActor(item.Actor, item.UserId is { } userId ? known.GetValueOrDefault(userId) : null),
            caseKey: item.CaseKey,
            issueKey: item.IssueKey,
            kind: item.Kind,
            title: item.Title);

    private sealed record CaseResult(ProvenIssue Issue, ReleaseCaseReader.LinkedCaseRow Case, CaseExecution Execution);

    private sealed record Tester(Guid ExecutionId, Guid? TokenId, string? UserKind, string? TokenPurpose, Guid? TokenRoleId);

    private sealed record Item(
        ReleaseChangeKind Kind,
        DateTimeOffset At,
        long KeySeq,
        string IssueKey,
        string? CaseKey,
        string Title,
        Guid? UserId,
        HomeActorKind Actor);
}

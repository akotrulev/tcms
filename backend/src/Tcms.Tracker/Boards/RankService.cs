using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Issues;
using IssueRow = Tcms.Tracker.Persistence.Issue;

namespace Tcms.Tracker.Boards;

/// <summary>
/// The Java <c>RankService</c>. <c>issue.rank</c> has no precision, so a midpoint always exists and placing one row never
/// rewrites another, until the digits pass <see cref="RankRules.MaxScale"/> and the project is respaced. A new issue's rank is
/// V5's trigger's.
/// </summary>
internal sealed class RankService(TcmsDbContext db, ProjectScope scope, ICompanyContext companyContext) : IRankService
{
    private const string Contribute = "project:contribute";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public async Task<TrackerGate<RankOutcome>> PlaceAsync(
        Guid userId, string key, RankInput input, CancellationToken cancellationToken)
    {
        using var activity = TrackerTelemetry.Source.StartActivity(TrackerTelemetry.IssueRankSpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, CompanyId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        try
        {
            if (await db.LiveByKeyAsync(key, cancellationToken) is not { } issue)
            {
                return new TrackerGate<RankOutcome>.Unreachable();
            }

            activity?.SetTag(TelemetryAttributes.ProjectId, issue.ProjectId);
            var gate = await scope.GatedAsync(
                userId, issue.ProjectId, Contribute, _ => ApplyAsync(issue, input, cancellationToken), cancellationToken);
            if (gate is TrackerGate<RankOutcome>.Allowed allowed)
            {
                activity?.SetTag(TelemetryAttributes.Outcome, allowed.Value.GetType().Name.ToLowerInvariant());
            }

            return gate;
        }
        catch (Exception failure)
        {
            activity.Failed(failure);
            throw;
        }
    }

    private async Task<RankOutcome> ApplyAsync(IssueRow issue, RankInput input, CancellationToken cancellationToken)
    {
        var (named, refusal) = RankRules.Read(issue.IssueKey, input);
        if (named is null)
        {
            return refusal!;
        }

        await using var transaction = await WriteTransaction.BeginAsync(db, cancellationToken);
        if (await db.LiveByKeyAsync(named.Key, cancellationToken) is not { } neighbour)
        {
            return RankRules.Unknown(named);
        }

        if (neighbour.ProjectId != issue.ProjectId)
        {
            return RankRules.OtherProject(named);
        }

        var target = await MidpointAroundAsync(issue.Id, neighbour, named.PlaceAfter, cancellationToken);
        var respaced = target.Scale > RankRules.MaxScale;
        if (respaced)
        {
            await RespaceAsync(issue.ProjectId, cancellationToken);
            await db.Entry(issue).ReloadAsync(cancellationToken);
            await db.Entry(neighbour).ReloadAsync(cancellationToken);
            target = await MidpointAroundAsync(issue.Id, neighbour, named.PlaceAfter, cancellationToken);
        }

        issue.RankAt(target);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new RankOutcome.Stale();
        }

        await transaction.CommitAsync(cancellationToken);
        return new RankOutcome.Placed(new RankResult(issue.IssueKey, target.ToString(CultureInfo.InvariantCulture), respaced));
    }

    /// <summary>
    /// The rank just after (or before) <paramref name="neighbour"/>. The far side of the gap excludes the row being moved, so
    /// the same request sent twice lands in the same place.
    /// </summary>
    private async Task<decimal> MidpointAroundAsync(
        Guid movedId, IssueRow neighbour, bool placeAfter, CancellationToken cancellationToken)
    {
        var beyond = await AdjacentRankAsync(movedId, neighbour, placeAfter, cancellationToken);
        return placeAfter ? RankRules.Midpoint(neighbour.Rank, beyond) : RankRules.Midpoint(beyond, neighbour.Rank);
    }

    /// <summary>Compared as the whole ordering tuple: two issues may share a rank, and stepping by rank alone skips one.</summary>
    private async Task<decimal?> AdjacentRankAsync(
        Guid movedId, IssueRow neighbour, bool placeAfter, CancellationToken cancellationToken)
    {
        var projectId = neighbour.ProjectId;
        var rank = neighbour.Rank;
        var createdAt = neighbour.CreatedAt;
        var neighbourId = neighbour.Id;

        // backend/src/main/java/com/tcms/tracker/board/RankService.java:218
        var query = placeAfter
            ? db.Database.SqlQuery<decimal>(
                $"""
                SELECT rank AS "Value" FROM issue
                 WHERE project_id = {projectId} AND deleted_at IS NULL AND id <> {movedId}
                   AND (rank, created_at, id) > ({rank}, {createdAt}, {neighbourId})
                 ORDER BY rank, created_at, id
                 LIMIT 1
                """)
            : db.Database.SqlQuery<decimal>(
                $"""
                SELECT rank AS "Value" FROM issue
                 WHERE project_id = {projectId} AND deleted_at IS NULL AND id <> {movedId}
                   AND (rank, created_at, id) < ({rank}, {createdAt}, {neighbourId})
                 ORDER BY rank DESC, created_at DESC, id DESC
                 LIMIT 1
                """);
        var rows = await query.ToListAsync(cancellationToken);
        return rows.Count == 0 ? null : rows[0];
    }

    /// <summary>Respaces the project to 1024, 2048, 3072… over its existing order: the one write to rows nobody named.</summary>
    private async Task RespaceAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var companyId = CompanyId;

        // backend/src/main/java/com/tcms/tracker/board/RankService.java:242
        await db.Database.ExecuteSqlAsync(
            $"""
            UPDATE issue i SET rank = ranked.seq * 1024
              FROM (SELECT id, row_number() OVER (ORDER BY rank, created_at, id) AS seq
                      FROM issue
                     WHERE company_id = {companyId}
                       AND project_id = {projectId}
                       AND deleted_at IS NULL) ranked
             WHERE i.id = ranked.id
            """,
            cancellationToken);
    }
}

using System.Diagnostics;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Project;
using Tcms.Tenancy;
using ProjectEntity = Tcms.Project.Persistence.Project;

namespace Tcms.Work.Home;

/// <summary>
/// What is in progress and what was done (spec 049), over the projects the caller may see: the lists as they are now, the
/// finished work of a period with who did each piece, and the digests.
/// </summary>
internal sealed class ActivityService(
    ProjectScope scope,
    ActivityFacts facts,
    NeedsYouFacts needsYouFacts,
    IPeopleDirectory people,
    ICompanyContext companyContext,
    TimeProvider time)
{
    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    /// <summary>The answer, or null when <paramref name="projectId"/> names no project the caller may see that is not archived.</summary>
    public async Task<HomeActivity?> ReadAsync(
        Guid userId, Guid? projectId, HomePeriod period, CancellationToken cancellationToken)
    {
        using var activity = WorkTelemetry.Source.StartActivity(WorkTelemetry.HomeActivitySpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, CompanyId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        if (projectId is { } narrowedTo)
        {
            activity?.SetTag(TelemetryAttributes.ProjectId, narrowedTo);
        }

        try
        {
            if (await scope.CurrentAsync(userId, projectId, cancellationToken) is not { } projects)
            {
                activity?.SetTag(TelemetryAttributes.Outcome, "not_found");
                return null;
            }

            var read = await ReadOverAsync(userId, projects, period, cancellationToken);
            activity?.SetTag(TelemetryAttributes.Outcome, "success");
            activity?.SetTag(WorkTelemetry.DoneTag, read.DoneTotal);
            return read;
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            activity.Failed(failure);
            throw;
        }
    }

    private async Task<HomeActivity> ReadOverAsync(
        Guid userId, IReadOnlyList<ProjectEntity> projects, HomePeriod period, CancellationToken cancellationToken)
    {
        var keys = projects.ToDictionary(project => project.Id, project => project.Key);
        var ids = keys.Keys.ToArray();
        var now = time.GetUtcNow();
        var from = HomeRules.PeriodStart(period, now);
        var issues = await facts.IssuesInProgressAsync(ids, HomeRules.InProgressIssueLimit, cancellationToken);
        var releases = await facts.ReleasesBeingTestedAsync(ids, cancellationToken);
        var runs = await facts.RunningRunsAsync(ids, cancellationToken);
        var pending = await needsYouFacts.PendingAiJobsAsync(ids, userId, now, cancellationToken);
        var running = await facts.RunningAiJobsAsync(ids, now, cancellationToken);
        var done = await facts.DoneAsync(ids, from, HomeRules.DoneLimit, cancellationToken);
        var finished = done.Select(row => row.IssueId).OfType<Guid>().ToArray();
        var history = ActorRules.Changes(await facts.IssueHistoryAsync(finished, cancellationToken))
            .ToLookup(change => change.IssueId);
        var aiWork = await facts.FinishedAiWorkAsync(ids, from, cancellationToken);
        var digests = await facts.DigestsAsync(ids, now - HomeRules.DigestShownFor, cancellationToken);

        var credited = done.Select(row => CreditOf(row, history)).ToList();
        var named = await people.ResolveAsync(
            CompanyId,
            issues.Select(row => row.AssigneeId).OfType<Guid>()
                .Concat(runs.Select(row => row.StartedBy))
                .Concat(credited.Select(credit => credit.Actor?.UserId).OfType<Guid>())
                .Concat(digests.Select(digest => digest.WrittenBy))
                .Distinct()
                .ToList(),
            cancellationToken);

        return new HomeActivity(
            aiQueued: pending.Where(row => HomeRules.WaitingReasonOf(row.Unattended, row.Agent) is null).Sum(row => row.Jobs),
            aiRunning: running,
            aiWork: aiWork
                .Select(row => new AiWorkDone(row.Jobs, row.JobKind, row.ProjectId, keys[row.ProjectId]))
                .OrderBy(line => line.ProjectKey, StringComparer.Ordinal)
                .ThenBy(line => line.JobKind, StringComparer.Ordinal)
                .ToList(),
            digests: digests
                .Select(digest => new Digest(
                    digest.Body,
                    Enum.Parse<DigestPayer>(digest.Payer),
                    new DateTimeOffset(digest.PeriodFrom, TimeSpan.Zero),
                    new DateTimeOffset(digest.PeriodTo, TimeSpan.Zero),
                    digest.ProjectId,
                    keys[digest.ProjectId],
                    new DateTimeOffset(digest.WrittenAt, TimeSpan.Zero),
                    named.GetValueOrDefault(digest.WrittenBy)))
                .OrderBy(digest => digest.ProjectKey, StringComparer.Ordinal)
                .ToList(),
            done: credited.Select(credit => ItemOf(credit, keys[credit.Row.ProjectId], named)).ToList(),
            doneTotal: done.Count == 0 ? 0 : done[0].Total,
            from: from,
            issues: issues
                .Select(row => new HomeIssue(
                    row.AssigneeId is { } assignee ? named.GetValueOrDefault(assignee) : null,
                    row.Blocked,
                    row.IssueKey,
                    row.ProjectId,
                    keys[row.ProjectId],
                    Enum.Parse<HomeIssueRole>(row.Role),
                    row.Summary,
                    row.Title))
                .ToList(),
            issuesTotal: issues.Count == 0 ? 0 : issues[0].Total,
            releases: releases
                .Select(row => new HomeRelease(
                    row.Failed, row.InProduction, row.Passed, row.ProjectId, keys[row.ProjectId], row.ReleaseId,
                    row.StackName, row.ToTest, row.Version))
                .ToList(),
            runs: runs
                .Select(row => new HomeRun(
                    row.AreaName, row.Part, keys[row.ProjectId], row.ReleaseId, row.RunId, row.StartedAt,
                    named[row.StartedBy]))
                .ToList(),
            to: now);
    }

    /// <summary>Who a finished piece of work is credited to, and whether AI ever changed the issue it is about.</summary>
    private static Credit CreditOf(DoneRow row, ILookup<Guid, IssueChange> history)
    {
        if (row.IssueId is not { } issueId)
        {
            return new Credit(row, row.ToActor(), WithAi: false);
        }

        return new Credit(
            row,
            ActorRules.FinishOf(history[issueId], row.At)?.Actor,
            history[issueId].Any(change => ActorRules.IsAi(ActorRules.KindOf(change.Actor))));
    }

    private static DoneItem ItemOf(Credit credit, string projectKey, IReadOnlyDictionary<Guid, UserRef> named)
    {
        var row = credit.Row;
        var by = new HomeActor(
            ActorRules.KindOf(credit.Actor),
            credit.Actor?.UserId is { } userId ? named.GetValueOrDefault(userId) : null);
        return new DoneItem(
            row.At, by, row.FindingId, row.IssueKey, Enum.Parse<DoneKind>(row.Kind), row.ProjectId, projectKey,
            row.ReleaseId, row.RunId, row.TestRunId, TitleOf(row), credit.WithAi);
    }

    private static string TitleOf(DoneRow row) => row switch
    {
        { StackName: { } stack, Version: { } version, Part: { } part } =>
            HomeRules.PartTitle(stack, version, row.AreaName, part),
        { StackName: { } stack, Version: { } version } => HomeRules.ReleaseTitle(stack, version),
        _ => row.Title,
    };

    private sealed record Credit(DoneRow Row, ChangeActor? Actor, bool WithAi);
}

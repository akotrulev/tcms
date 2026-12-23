using System.Diagnostics;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Tenancy;
using ProjectEntity = Tcms.Project.Persistence.Project;

namespace Tcms.Work.Home;

/// <summary>
/// The share of issue changes AI made (spec 049), for each project the caller may see and over them together. No figure is
/// per person: the actors are read only to say which of the three groups a change is in.
/// </summary>
internal sealed class AiShareService(ProjectScope scope, ShareFacts facts, ICompanyContext companyContext, TimeProvider time)
{
    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    /// <summary>The answer, or null when <paramref name="projectId"/> names no project the caller may see that is not archived.</summary>
    public async Task<AiShare?> ReadAsync(Guid userId, Guid? projectId, CancellationToken cancellationToken)
    {
        using var activity = WorkTelemetry.Source.StartActivity(WorkTelemetry.HomeAiShareSpan);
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

            var read = await ReadOverAsync(projects, cancellationToken);
            activity?.SetTag(TelemetryAttributes.Outcome, "success");
            return read;
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            activity.Failed(failure);
            throw;
        }
    }

    private async Task<AiShare> ReadOverAsync(IReadOnlyList<ProjectEntity> projects, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var weeks = ShareRules.WeekStarts(now);
        var windows = projects.Select(project => ShareRules.BaselineWindow(project.AiShareFrom)).ToList();
        var rows = await facts.ChangesAsync(
            projects.Select(project => project.Id).ToArray(),
            windows.Select(window => window.From).ToArray(),
            windows.Select(window => window.Until).ToArray(),
            ShareRules.StartOf(weeks[0]),
            ShareRules.RecentStart(now),
            cancellationToken);
        var tallies = rows.ToLookup(row => row.ProjectId, TallyOf);
        var together = rows.Select(TallyOf).ToList();

        return new AiShare(
            last30Days: ShareRules.Recent(together),
            projects: projects
                .OrderBy(project => project.Key, StringComparer.Ordinal)
                .Select(project =>
                {
                    var own = tallies[project.Id].ToList();
                    return new ProjectAiShare(
                        ShareRules.BaselineOf(project.AiShareFrom, now, own),
                        ShareRules.Recent(own),
                        project.Id,
                        project.Key,
                        ShareRules.Weeks(weeks, own));
                })
                .ToList(),
            weeks: ShareRules.Weeks(weeks, together));
    }

    private static ShareTally TallyOf(ShareRow row) =>
        new(ActorRules.KindOf(row.ToActor()), row.Week, row.Changes, row.Recent, row.Baseline);
}

using System.Diagnostics;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Project;
using Tcms.Tenancy;
using ProjectEntity = Tcms.Project.Persistence.Project;

namespace Tcms.Work.Home;

/// <summary>
/// What the caller does next (plan 051): everything that waits on them or on anyone, the cases to run and the failed ones of
/// the open releases, ranked. Reading it records nothing.
/// </summary>
internal sealed class TodayService(
    ProjectScope scope,
    NeedsYouService needsYou,
    IReleaseProofs proofs,
    TodayFacts facts,
    ICompanyContext companyContext,
    TimeProvider time)
{
    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    /// <summary>Today, or null when <paramref name="projectId"/> names no project the caller may see that is not archived.</summary>
    public async Task<Today?> ReadAsync(Guid userId, Guid? projectId, CancellationToken cancellationToken)
    {
        using var activity = WorkTelemetry.Source.StartActivity(WorkTelemetry.HomeTodaySpan);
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

            var today = TodayRules.Ranked(await ItemsAsync(userId, projects, cancellationToken));
            activity?.SetTag(TelemetryAttributes.Outcome, "success");
            activity?.SetTag(WorkTelemetry.ItemsTag, today.YoursTotal + today.OpenTotal);
            return today;
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            activity.Failed(failure);
            throw;
        }
    }

    private async Task<IReadOnlyList<TodayItem>> ItemsAsync(
        Guid userId, IReadOnlyList<ProjectEntity> projects, CancellationToken cancellationToken)
    {
        if (projects.Count == 0)
        {
            return [];
        }

        var waiting = await needsYou.WaitingAsync(userId, projects, cancellationToken);
        var releases = await facts.ReleasesAsync(
            waiting.Select(item => item.ReleaseId).OfType<Guid>().Distinct().ToArray(), cancellationToken);
        var keys = projects.ToDictionary(project => project.Id, project => project.Key);
        var open = await proofs.ForOpenReleasesAsync(keys.Keys, cancellationToken);
        var now = time.GetUtcNow();
        return
        [
            .. waiting.Select(item => TodayRules.Of(
                item, item.ReleaseId is { } releaseId ? releases.GetValueOrDefault(releaseId) : null)),
            .. open.SelectMany(release => TodayRules.Testing(userId, release, keys[release.ProjectId], now)),
        ];
    }
}

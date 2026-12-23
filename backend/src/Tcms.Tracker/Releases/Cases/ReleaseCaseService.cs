using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Issues;
using ProjectEntity = Tcms.Project.Persistence.Project;
using ReleaseRow = Tcms.Tracker.Persistence.Release;
using StackRow = Tcms.Tracker.Persistence.Stack;

namespace Tcms.Tracker.Releases.Cases;

/// <summary>
/// One release issue's linked cases and their results (plan 047), read with <c>project:read</c> by people and assistants
/// alike. Reading records nothing.
/// </summary>
internal sealed class ReleaseCaseService(
    TcmsDbContext db, ProjectScope scope, ReleaseCaseReader reader, ICompanyContext companyContext)
{
    private const string Read = "project:read";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public async Task<TrackerGate<ReleaseCaseRead>> ReadAsync(
        Guid userId, Guid releaseId, string key, CancellationToken cancellationToken) =>
        await db.Set<ReleaseRow>().AsNoTracking()
                .SingleOrDefaultAsync(release => release.Id == releaseId, cancellationToken) is { } found
            ? await scope.GatedAsync(
                userId, found.ProjectId, Read,
                project => TracedAsync(userId, project, found, key, cancellationToken), cancellationToken)
            : new TrackerGate<ReleaseCaseRead>.Unreachable();

    private async Task<ReleaseCaseRead> TracedAsync(
        Guid userId, ProjectEntity project, ReleaseRow release, string key, CancellationToken cancellationToken)
    {
        using var activity = TrackerTelemetry.Source.StartActivity(TrackerTelemetry.CaseReleaseReadSpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, CompanyId);
        activity?.SetTag(TelemetryAttributes.ProjectId, project.Id);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        activity?.SetTag(TrackerTelemetry.ReleaseTag, release.Id);
        try
        {
            var read = await CasesOfAsync(release, key, cancellationToken);
            activity?.SetTag(TelemetryAttributes.Outcome, read.Name);
            return read;
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            activity.Failed(failure);
            throw;
        }
    }

    private async Task<ReleaseCaseRead> CasesOfAsync(ReleaseRow release, string key, CancellationToken cancellationToken)
    {
        if (release.Status == nameof(ReleaseStatus.OPEN))
        {
            return new ReleaseCaseRead.NotCut();
        }

        if (await db.LiveByKeyAsync(key, cancellationToken) is not { } issue || issue.ProjectId != release.ProjectId)
        {
            return new ReleaseCaseRead.NotFound();
        }

        var held = await ReleaseIssues.ReadAsync(db, release, cancellationToken);
        if (held.Listed.All(listed => listed.Id != issue.Id))
        {
            return new ReleaseCaseRead.NotAReleaseIssue();
        }

        var stackName = await db.Set<StackRow>().AsNoTracking()
            .Where(stack => stack.Id == release.StackId)
            .Select(stack => stack.Name)
            .SingleAsync(cancellationToken);
        var catalogue = await IssueCatalogue.LoadAsync(db, [release.ProjectId], cancellationToken);
        return new ReleaseCaseRead.Found(await reader.CasesAsync(
            release, stackName, issue, held.Tasks[issue.Id].ToList(), catalogue, cancellationToken));
    }
}

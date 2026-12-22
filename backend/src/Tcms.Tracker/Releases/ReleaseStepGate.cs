using Microsoft.EntityFrameworkCore;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using ProjectEntity = Tcms.Project.Persistence.Project;
using ReleaseRow = Tcms.Tracker.Persistence.Release;

namespace Tcms.Tracker.Releases;

/// <summary>
/// The gate of a release's steps and smoke tests (plan 043): the release must be reachable, then the caller a person where the
/// operation records one, then hold <c>project:contribute</c>. The person comes first because a CI credential holds no
/// <c>project:contribute</c>, and what it is told is that only a person does this.
/// </summary>
internal sealed class ReleaseStepGate(TcmsDbContext db, ProjectScope scope, IProjectAccess access, ITokenContext token)
{
    private const string Contribute = "project:contribute";

    /// <summary>For a write only a signed-in person makes.</summary>
    public Task<TrackerGate<ReleaseStepOutcome>> PersonAsync(
        Guid userId,
        Guid releaseId,
        Func<ProjectEntity, ReleaseRow, Task<ReleaseStepOutcome>> work,
        CancellationToken cancellationToken) =>
        OnReleaseAsync(userId, releaseId, personOnly: true, work, cancellationToken);

    /// <summary>For a read an assistant may make too.</summary>
    public Task<TrackerGate<ReleaseStepOutcome>> ContributorAsync(
        Guid userId,
        Guid releaseId,
        Func<ProjectEntity, ReleaseRow, Task<ReleaseStepOutcome>> work,
        CancellationToken cancellationToken) =>
        OnReleaseAsync(userId, releaseId, personOnly: false, work, cancellationToken);

    private async Task<TrackerGate<ReleaseStepOutcome>> OnReleaseAsync(
        Guid userId,
        Guid releaseId,
        bool personOnly,
        Func<ProjectEntity, ReleaseRow, Task<ReleaseStepOutcome>> work,
        CancellationToken cancellationToken)
    {
        if (await db.Set<ReleaseRow>().AsNoTracking()
                .SingleOrDefaultAsync(release => release.Id == releaseId, cancellationToken) is not { } found
            || await scope.VisibleAsync(userId, found.ProjectId, cancellationToken) is not { } project)
        {
            return new TrackerGate<ReleaseStepOutcome>.Unreachable();
        }

        if (personOnly && token.Token is not null)
        {
            return new TrackerGate<ReleaseStepOutcome>.Allowed(new ReleaseStepOutcome.PersonRequired());
        }

        return await access.CanDoAsync(userId, project.Id, Contribute, cancellationToken)
            ? new TrackerGate<ReleaseStepOutcome>.Allowed(await work(project, found))
            : new TrackerGate<ReleaseStepOutcome>.Denied();
    }
}

namespace Tcms.Tracker.Releases.Packs;

/// <summary>This module's reading of <c>assist.pack_job_finished</c>, which it handles. The member names are a wire format.</summary>
/// <param name="StartedAt">When the run that ended began: what was written since is its own.</param>
internal sealed record PackJobFinished(
    Guid ProjectId, Guid ReleaseId, Guid? AreaId, int Part, Guid? RequestedBy, bool Unattended, DateTimeOffset StartedAt);

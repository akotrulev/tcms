namespace Tcms.Assist.Jobs;

/// <summary>This module's reading of <c>assist.pack_job_finished</c>, which it raises. The member names are a wire format.</summary>
internal sealed record PackJobFinished(
    Guid ProjectId, Guid ReleaseId, Guid? AreaId, int Part, Guid? RequestedBy, bool Unattended, DateTimeOffset StartedAt);

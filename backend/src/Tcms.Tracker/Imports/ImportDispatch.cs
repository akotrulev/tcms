using System.Diagnostics;

namespace Tcms.Tracker.Imports;

/// <summary>
/// Everything an accepted run needs — the Java <c>ImportDispatch</c>. It crosses to <see cref="ImportRunner"/> in memory and
/// is written nowhere, because it carries the source's credential: a restart loses the run, and <see cref="ImportReaper"/>
/// fails it. A class and not a record, so that printing one prints nothing of what it holds.
/// </summary>
internal sealed class ImportDispatch(
    Guid companyId, Guid runId, Guid projectId, Guid actorId, ConfirmedImport confirmed, ActivityContext trace)
{
    public Guid CompanyId { get; } = companyId;

    public Guid RunId { get; } = runId;

    public Guid ProjectId { get; } = projectId;

    public Guid ActorId { get; } = actorId;

    public ConfirmedImport Confirmed { get; } = confirmed;

    /// <summary>The accepting request's trace, so that the run is found from the call that started it.</summary>
    public ActivityContext Trace { get; } = trace;
}

using Tcms.Tracker.Imports;

namespace Tcms.Tracker.Pending;

/// <summary>Plan 030 Q3's stand-in until B8 ports the reaper.</summary>
internal sealed class PendingImportReaper : IImportReaper
{
    public Task<int> ReapOpenCompanyAsync(CancellationToken cancellationToken) => throw new NotImplementedException("B8");
}

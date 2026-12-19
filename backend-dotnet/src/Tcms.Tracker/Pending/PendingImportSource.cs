using Tcms.Http.Contract;
using Tcms.Tracker.Imports;
using SourceProject = Tcms.Tracker.Imports.SourceProject;

namespace Tcms.Tracker.Pending;

/// <summary>Plan 030 Q3's stand-in until B7 ports the Jira and Azure DevOps sources.</summary>
internal sealed class PendingImportSource : IImportSource
{
    public bool Supports(ImportProvider provider) => throw new NotImplementedException("B7");

    public Task<IReadOnlyList<SourceProject>> ProjectsAsync(ImportConnection connection, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B7");

    public Task<IReadOnlyList<string>> StatusNamesAsync(
        ImportConnection connection, string projectKey, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B7");

    public Task<SourceProjectSnapshot> SnapshotAsync(
        ImportConnection connection, string projectKey, Action<int> onProgress, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B7");
}

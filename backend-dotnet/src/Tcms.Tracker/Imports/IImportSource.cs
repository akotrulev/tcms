using Tcms.Http.Contract;

namespace Tcms.Tracker.Imports;

/// <summary>The Java <c>ImportSource</c>: one read pass against a source system. Nothing here writes.</summary>
public interface IImportSource
{
    /// <summary>Which provider this implementation answers for.</summary>
    bool Supports(ImportProvider provider);

    /// <summary>The projects this credential can see.</summary>
    /// <exception cref="ImportSourceUnavailableException">The source rejected the credential or did not answer.</exception>
    Task<IReadOnlyList<SourceProject>> ProjectsAsync(ImportConnection connection, CancellationToken cancellationToken);

    /// <summary>The names of every status the source project's workflow defines, whether or not an issue is in it.</summary>
    /// <exception cref="ImportSourceUnavailableException">On every source-side failure.</exception>
    Task<IReadOnlyList<string>> StatusNamesAsync(
        ImportConnection connection, string projectKey, CancellationToken cancellationToken);

    /// <summary>Everything one source project holds, read whole.</summary>
    /// <param name="onProgress">Called once per page with the running issue count; never with a credential.</param>
    /// <exception cref="ImportSourceUnavailableException">On every source-side failure.</exception>
    Task<SourceProjectSnapshot> SnapshotAsync(
        ImportConnection connection, string projectKey, Action<int> onProgress, CancellationToken cancellationToken);
}

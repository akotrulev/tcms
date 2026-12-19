using Tcms.Http.Contract;
using Tcms.Tracker.Imports;
using SourceProject = Tcms.Tracker.Imports.SourceProject;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// A source system under the test's control, and the only way the failures the import exists to handle can be driven at all.
/// Ports the Java <c>FakeImportSource</c> (plan 030 Q3). <see cref="ImportFixture"/> registers one instance as the host's only
/// <see cref="IImportSource"/> (D4), so it claims every provider.
/// </summary>
public sealed class FakeImportSource : IImportSource
{
    private const string NotFound = "That project was not found, or this account cannot read it.";

    private readonly List<SourceProject> projects = [];
    private readonly Dictionary<string, SourceProjectSnapshot> snapshots = new(StringComparer.Ordinal);
    private readonly List<int> progress = [];
    private readonly List<string> extraStatuses = [];

    private int failAfter = -1;
    private int rejectingStatus;
    private int pageSize = 50;
    private int snapshotCalls;

    /// <summary>The running counts handed to <c>onProgress</c>, in order.</summary>
    public IReadOnlyList<int> ProgressReports => [.. progress];

    /// <summary>How many whole reads were asked for.</summary>
    public int SnapshotCalls => snapshotCalls;

    /// <summary>Back to answering nothing; <see cref="ImportFixture"/> calls it before every test.</summary>
    public FakeImportSource Reset()
    {
        projects.Clear();
        snapshots.Clear();
        progress.Clear();
        extraStatuses.Clear();
        failAfter = -1;
        rejectingStatus = 0;
        pageSize = 50;
        snapshotCalls = 0;
        return this;
    }

    public FakeImportSource Holding(SourceProject project, SourceProjectSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(project);
        projects.Add(project);
        snapshots[project.Key] = snapshot;
        return this;
    }

    /// <summary>Throw once this many issues have been read, as a real source going away mid-page does.</summary>
    public FakeImportSource FailAfter(int issues)
    {
        failAfter = issues;
        return this;
    }

    /// <summary>Refuse every call: 401, 403 or a connection that never answers, told apart by the message.</summary>
    public FakeImportSource Rejecting(int status)
    {
        rejectingStatus = status;
        return this;
    }

    /// <summary>A status the workflow defines that no issue is in.</summary>
    public FakeImportSource AlsoDefining(params string[] statusNames)
    {
        extraStatuses.AddRange(statusNames);
        return this;
    }

    /// <summary>How many issues one page reports.</summary>
    public FakeImportSource Paging(int size)
    {
        pageSize = size;
        return this;
    }

    public bool Supports(ImportProvider provider) => true;

    public Task<IReadOnlyList<SourceProject>> ProjectsAsync(ImportConnection connection, CancellationToken cancellationToken)
    {
        RefuseIfAsked();
        return Task.FromResult<IReadOnlyList<SourceProject>>([.. projects]);
    }

    /// <summary>The held snapshot's status names plus whatever <see cref="AlsoDefining"/> added.</summary>
    public Task<IReadOnlyList<string>> StatusNamesAsync(
        ImportConnection connection, string projectKey, CancellationToken cancellationToken)
    {
        RefuseIfAsked();
        var held = Held(projectKey);
        return Task.FromResult<IReadOnlyList<string>>(
            [.. held.Statuses.Select(status => status.Name).Concat(extraStatuses).Distinct()]);
    }

    public Task<SourceProjectSnapshot> SnapshotAsync(
        ImportConnection connection, string projectKey, Action<int> onProgress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(onProgress);
        RefuseIfAsked();
        snapshotCalls++;
        var held = Held(projectKey);
        var read = 0;
        foreach (var _ in held.Issues)
        {
            read++;
            if (failAfter >= 0 && read > failAfter)
            {
                throw new ImportSourceUnavailableException($"The source system stopped answering after {failAfter} issues.");
            }

            if (read % pageSize == 0)
            {
                Report(read, onProgress);
            }
        }

        Report(read, onProgress);
        return Task.FromResult(held);
    }

    private void Report(int read, Action<int> onProgress)
    {
        progress.Add(read);
        onProgress(read);
    }

    private SourceProjectSnapshot Held(string projectKey) =>
        snapshots.TryGetValue(projectKey, out var held) ? held : throw new ImportSourceUnavailableException(NotFound);

    private void RefuseIfAsked()
    {
        if (rejectingStatus != 0)
        {
            throw new ImportSourceUnavailableException($"The source system answered {rejectingStatus}.");
        }
    }
}

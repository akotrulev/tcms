namespace Tcms.Reporting;

/// <summary>
/// What a report reads about runs, cases and quarantines, each bounded to one project: the reads of the Java
/// <c>ExecutionSource</c>. Row-level security bounds the company and no further. Plan 031 B2 implements it.
/// </summary>
public interface IExecutionSource
{
    /// <summary>Keys and titles of those of <paramref name="caseIds"/> that are cases of the project, deleted ones included.</summary>
    Task<IReadOnlyDictionary<Guid, CaseLabel>> CaseLabelsAsync(
        Guid projectId, IReadOnlyCollection<Guid> caseIds, CancellationToken cancellationToken);

    /// <summary>The version numbers of those of <paramref name="versionIds"/> that belong to a case of the project.</summary>
    Task<IReadOnlyDictionary<Guid, int>> CaseVersionNumbersAsync(
        Guid projectId, IReadOnlyCollection<Guid> versionIds, CancellationToken cancellationToken);

    /// <summary>The project's live quarantines, ordered by the case's key number.</summary>
    Task<IReadOnlyList<QuarantinedCase>> QuarantinedCasesAsync(Guid projectId, CancellationToken cancellationToken);
}

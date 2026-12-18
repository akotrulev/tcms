using Tcms.Http;

namespace Tcms.Execution.Persistence;

public sealed partial class TestExecution
{
    /// <summary>One row of a new run's checklist, pinned to the case version current at this instant and holding no result.</summary>
    internal static TestExecution Materialise(
        Guid id,
        Guid companyId,
        Guid projectId,
        Guid runId,
        Guid caseId,
        Guid caseVersionId,
        Guid? assigneeId,
        string? releaseVersion,
        DateTimeOffset now) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            ProjectId = projectId,
            RunId = runId,
            CaseId = caseId,
            CaseVersionId = caseVersionId,
            AssigneeId = assigneeId,
            ReleaseVersion = releaseVersion,
            ReleaseSortKey = Http.ReleaseSortKey.Of(releaseVersion),
            CreatedAt = now.UtcDateTime,
            UpdatedAt = now.UtcDateTime,
        };
}

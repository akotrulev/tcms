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

    /// <summary>
    /// A verdict, first or amended. Comment and duration are the request's: one left out clears the stored value. The version
    /// is bumped by hand, so a second writer that read the same row fails on save. An ingested verdict has no actor: the
    /// token's owner did not run the test.
    /// </summary>
    internal void Record(Guid statusId, Guid? actorId, Guid? tokenId, string? comment, long? durationMs, DateTimeOffset now)
    {
        StatusId = statusId;
        ExecutedBy = actorId;
        ExecutedByToken = tokenId;
        ExecutedAt = now.UtcDateTime;
        Comment = comment;
        DurationMs = durationMs;
        UpdatedAt = now.UtcDateTime;
        LockVersion++;
    }

    internal void AssignTo(Guid? assigneeId, DateTimeOffset now)
    {
        AssigneeId = assigneeId;
        UpdatedAt = now.UtcDateTime;
        LockVersion++;
    }
}

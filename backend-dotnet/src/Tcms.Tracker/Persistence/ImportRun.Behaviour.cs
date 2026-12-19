using Tcms.Tracker.Imports;

namespace Tcms.Tracker.Persistence;

/// <summary>
/// The states and writers of the Java <c>ImportRun</c>: <c>RUNNING</c> becomes <c>COMPLETED</c> or <c>FAILED</c>. The failing
/// half is <see cref="ImportQueries.FailRunAsync"/>, which only a <c>RUNNING</c> row takes.
/// </summary>
public sealed partial class ImportRun
{
    internal const string Running = "RUNNING";
    internal const string Completed = "COMPLETED";
    internal const string Failed = "FAILED";

    /// <summary>The row the <c>202</c> returns, every count at zero, committed before the source is read.</summary>
    internal static ImportRun Start(
        Guid id,
        Guid companyId,
        Guid projectId,
        string provider,
        string siteUrl,
        string? accountEmail,
        string sourceProjectKey,
        bool labelPerSprint,
        bool preserveBacklogOrder,
        Guid startedBy,
        string? idempotencyKey,
        DateTimeOffset now) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            ProjectId = projectId,
            Provider = provider,
            SiteUrl = siteUrl,
            AccountEmail = accountEmail,
            SourceProjectKey = sourceProjectKey,
            Status = Running,
            LabelPerSprint = labelPerSprint,
            BacklogOrderPreserved = preserveBacklogOrder,
            StatusMapping = "[]",
            People = "[]",
            StartedAt = now.UtcDateTime,
            StartedBy = startedBy,
            CreatedIdempotencyKey = idempotencyKey,
        };

    /// <summary>
    /// The terminal success, counts and both documents together. A run the reaper gave up on and that finished after all is
    /// completed: what it wrote is there.
    /// </summary>
    internal void Complete(ImportCounts counts, string statusMappingJson, string peopleJson, DateTimeOffset now)
    {
        Status = Completed;
        IssuesImported = counts.Issues;
        ReleasesCreated = counts.Releases;
        CommentsImported = counts.Comments;
        LabelsCreated = counts.Labels;
        DroppedValueCount = counts.DroppedValues;
        StatusMapping = statusMappingJson;
        People = peopleJson;
        FailureReason = null;
        FinishedAt = now.UtcDateTime;
    }
}

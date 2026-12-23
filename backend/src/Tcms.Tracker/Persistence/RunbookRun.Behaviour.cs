using Tcms.Http.Contract;

namespace Tcms.Tracker.Persistence;

/// <summary>A run is started <c>RUNNING</c>. A later start of its part, or its release's close, abandons it.</summary>
public sealed partial class RunbookRun
{
    internal static RunbookRun Start(
        Guid id,
        Guid companyId,
        Guid projectId,
        Guid releaseId,
        Guid? areaId,
        short part,
        int number,
        Guid userId,
        string? assistant,
        string build,
        string environment,
        DateTimeOffset now) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            ProjectId = projectId,
            ReleaseId = releaseId,
            AreaId = areaId,
            Part = part,
            Number = number,
            Status = nameof(RunbookRunStatus.RUNNING),
            StartedBy = userId,
            Assistant = assistant,
            Build = build,
            Environment = environment,
            StartedAt = now.UtcDateTime,
            Deviations = "[]",
        };

    /// <summary>A <c>RUNNING</c> run finishes once, and nothing of it changes after.</summary>
    internal void Finish(string deviations, string? leftBehind, DateTimeOffset now)
    {
        Status = nameof(RunbookRunStatus.FINISHED);
        Deviations = deviations;
        LeftBehind = leftBehind;
        FinishedAt = now.UtcDateTime;
    }
}

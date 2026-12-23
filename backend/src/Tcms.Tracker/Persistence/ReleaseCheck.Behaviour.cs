using Tcms.Http.Contract;
using Tcms.Tracker.Releases;

namespace Tcms.Tracker.Persistence;

/// <summary>The writer of a release check. A row is added and never changed.</summary>
public sealed partial class ReleaseCheck
{
    /// <summary>A verdict on one issue of a release, in the name of <paramref name="userId"/>.</summary>
    /// <param name="movedAt">The status time a failure gave the issue when it moved it, or null when it moved nothing.</param>
    internal static ReleaseCheck Verdict(
        Guid id,
        Guid companyId,
        Guid releaseId,
        Guid issueId,
        RecordedVerdict verdict,
        DateTime? movedAt,
        Guid userId,
        DateTimeOffset now) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            ReleaseId = releaseId,
            IssueId = issueId,
            Result = verdict.Result.ToString(),
            Checked = verdict.Checked?.ToString(),
            Note = verdict.Note,
            MovedAt = movedAt,
            CreatedAt = now.UtcDateTime,
            CreatedBy = userId,
        };

    /// <summary>Names the runbook run a verdict comes from; set before the row is added.</summary>
    /// <param name="byRun">Finishing the run recorded it, rather than a person who named the run.</param>
    internal void NameRun(Guid runId, bool byRun)
    {
        RunId = runId;
        ByRun = byRun;
    }

    /// <summary>Names the finding a verdict was recorded from; set before the row is added.</summary>
    internal void NameFinding(Guid findingId) => FindingId = findingId;

    /// <summary>A person's smoke test of a release in production: a check that names no issue.</summary>
    internal static ReleaseCheck SmokeTest(
        Guid id, Guid companyId, Guid releaseId, RecordedSmokeTest smoke, Guid userId, DateTimeOffset now) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            ReleaseId = releaseId,
            Result = smoke.Result.ToString(),
            Note = smoke.Note,
            CreatedAt = now.UtcDateTime,
            CreatedBy = userId,
        };

    internal TestVerdictResult Outcome => Enum.Parse<TestVerdictResult>(Result);

    internal LatestCheck AsLatest() => new(Outcome, CreatedAt);

    internal CheckedSurface? Surface => Checked is null ? null : Enum.Parse<CheckedSurface>(Checked);
}

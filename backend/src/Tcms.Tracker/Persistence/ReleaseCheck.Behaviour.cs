using Tcms.Http.Contract;
using Tcms.Tracker.Releases;

namespace Tcms.Tracker.Persistence;

/// <summary>The writer of a release check. A row is added and never changed.</summary>
public sealed partial class ReleaseCheck
{
    /// <summary>A person's verdict on one issue of a release.</summary>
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

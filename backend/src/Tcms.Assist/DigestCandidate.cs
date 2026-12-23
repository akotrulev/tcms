namespace Tcms.Assist;

/// <summary>What the daily queue knows of one project that has a server agent.</summary>
/// <param name="ProjectId">The project.</param>
/// <param name="ProjectKey">Its key, which the job is titled by.</param>
/// <param name="Archived">Whether the project is archived.</param>
/// <param name="DailyDigest">The server agent's <b>Daily digest</b> switch.</param>
/// <param name="Enabled">Whether the server agent is on.</param>
/// <param name="KeyRefused">Whether the vendor refused its key.</param>
/// <param name="MonthlyTokenBudget">Its budget.</param>
/// <param name="TokensThisMonth">What it has spent of it this UTC month.</param>
/// <param name="ChangedSinceYesterday">Whether an issue or release changed in the last 24 hours.</param>
/// <param name="DigestOpen">Whether a digest job is pending or running: it holds the dedupe key.</param>
/// <param name="NewestDigestAt">When the newest digest job was stored, or null for none.</param>
internal sealed record DigestCandidate(
    Guid ProjectId,
    string ProjectKey,
    bool Archived,
    bool DailyDigest,
    bool Enabled,
    bool KeyRefused,
    long MonthlyTokenBudget,
    long TokensThisMonth,
    bool ChangedSinceYesterday,
    bool DigestOpen,
    DateTime? NewestDigestAt)
{
    /// <summary>Whether the pass queues a digest of this project.</summary>
    /// <param name="lastHour">The newest digest hour that has passed.</param>
    public bool Qualifies(DateTimeOffset lastHour) =>
        !Archived && DailyDigest && Enabled && !KeyRefused && TokensThisMonth < MonthlyTokenBudget
        && ChangedSinceYesterday && !DigestOpen && !(NewestDigestAt >= lastHour.UtcDateTime);
}

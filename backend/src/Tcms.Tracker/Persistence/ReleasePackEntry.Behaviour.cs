namespace Tcms.Tracker.Persistence;

/// <summary>The writers of a sheet entry.</summary>
public sealed partial class ReleasePackEntry
{
    /// <summary>The first write of an issue's entry in a release.</summary>
    /// <param name="noScreen">No screen shows it; null is false here.</param>
    /// <param name="hold">True for a signed-in person's save, which holds the entry.</param>
    internal static ReleasePackEntry Write(
        Guid id,
        Guid companyId,
        Guid projectId,
        Guid releaseId,
        Guid issueId,
        string body,
        string questions,
        bool evidenceOnly,
        bool? noScreen,
        string materialVersion,
        Guid userId,
        bool hold,
        DateTimeOffset now)
    {
        var entry = new ReleasePackEntry
        {
            Id = id,
            CompanyId = companyId,
            ProjectId = projectId,
            ReleaseId = releaseId,
            IssueId = issueId,
        };
        entry.Set(body, questions, evidenceOnly, noScreen, materialVersion, userId, hold, now);
        return entry;
    }

    /// <summary>A later write replaces the whole entry; a redraft that was asked for has then happened.</summary>
    /// <param name="noScreen">No screen shows it; null keeps what the entry has.</param>
    internal void Rewrite(
        string body,
        string questions,
        bool evidenceOnly,
        bool? noScreen,
        string materialVersion,
        Guid userId,
        bool hold,
        DateTimeOffset now)
    {
        Set(body, questions, evidenceOnly, noScreen, materialVersion, userId, hold, now);
        LockVersion++;
    }

    /// <summary>
    /// Lets the next token write replace the entry, and asks a writer to. No <see cref="LockVersion"/> bump: nothing anybody
    /// read has changed, and the caller holds the release's lock, which a save waits for.
    /// </summary>
    internal void AskRedraft(DateTimeOffset now) => RedraftRequestedAt = now.UtcDateTime;

    private void Set(
        string body,
        string questions,
        bool evidenceOnly,
        bool? noScreen,
        string materialVersion,
        Guid userId,
        bool hold,
        DateTimeOffset now)
    {
        NoScreen = noScreen ?? NoScreen;
        Body = body;
        Questions = questions;
        EvidenceOnly = evidenceOnly;
        MaterialVersion = materialVersion;
        WrittenById = userId;
        WrittenAt = now.UtcDateTime;
        EditedById = hold ? userId : null;
        RedraftRequestedAt = null;
    }
}

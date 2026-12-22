namespace Tcms.Tracker.Persistence;

/// <summary>The writers of a sheet entry.</summary>
public sealed partial class ReleasePackEntry
{
    /// <summary>The first write of an issue's entry in a release.</summary>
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
        entry.Set(body, questions, evidenceOnly, materialVersion, userId, hold, now);
        return entry;
    }

    /// <summary>A later write replaces the whole entry; a redraft that was asked for has then happened.</summary>
    internal void Rewrite(
        string body, string questions, bool evidenceOnly, string materialVersion, Guid userId, bool hold, DateTimeOffset now)
    {
        Set(body, questions, evidenceOnly, materialVersion, userId, hold, now);
        LockVersion++;
    }

    private void Set(
        string body, string questions, bool evidenceOnly, string materialVersion, Guid userId, bool hold, DateTimeOffset now)
    {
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

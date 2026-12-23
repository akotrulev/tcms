namespace Tcms.Tracker.Persistence;

/// <summary>A note is added and never edited (plan 046).</summary>
public sealed partial class ReleaseFindingNote
{
    internal static ReleaseFindingNote Add(
        Guid id, Guid companyId, Guid findingId, string body, Guid? runId, Guid userId, bool byToken, DateTimeOffset now) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            FindingId = findingId,
            Body = body,
            RunId = runId,
            CreatedAt = now.UtcDateTime,
            CreatedBy = userId,
            ByToken = byToken,
        };
}

namespace Tcms.Tracker.Persistence;

/// <summary>One saved text. A row is added and never changed.</summary>
public sealed partial class RunbookRevision
{
    internal static RunbookRevision OfNotes(
        Guid id, Guid companyId, Guid runbookId, string body, Guid userId, bool byToken, DateTimeOffset now) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            RunbookId = runbookId,
            Body = body,
            Carries = "[]",
            CaseKeys = "[]",
            CreatedBy = userId,
            ByToken = byToken,
            CreatedAt = now.UtcDateTime,
        };

    /// <param name="carries">The <c>carries</c> column's JSON.</param>
    /// <param name="caseKeys">The <c>case_keys</c> column's JSON.</param>
    internal static RunbookRevision OfTest(
        Guid id,
        Guid companyId,
        Guid runbookId,
        Guid testId,
        string title,
        string body,
        string carries,
        string caseKeys,
        Guid userId,
        bool byToken,
        DateTimeOffset now) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            RunbookId = runbookId,
            TestId = testId,
            Title = title,
            Body = body,
            Carries = carries,
            CaseKeys = caseKeys,
            CreatedBy = userId,
            ByToken = byToken,
            CreatedAt = now.UtcDateTime,
        };
}

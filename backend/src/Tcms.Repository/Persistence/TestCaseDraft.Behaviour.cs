namespace Tcms.Repository.Persistence;

/// <summary>The Java <c>TestCaseDraft</c>: one buffer per person per case, replaced wholesale by each autosave.</summary>
public sealed partial class TestCaseDraft
{
    internal static TestCaseDraft Buffer(Guid caseId, Guid userId, Guid companyId, string content, DateTimeOffset now) =>
        new()
        {
            CaseId = caseId,
            UserId = userId,
            CompanyId = companyId,
            Content = content,
            UpdatedAt = now.UtcDateTime,
        };

    internal void Overwrite(string content, DateTimeOffset now)
    {
        Content = content;
        UpdatedAt = now.UtcDateTime;
    }
}

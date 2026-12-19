namespace Tcms.Execution.Persistence;

public sealed partial class AutomationKeyMapping
{
    /// <summary>A person's statement that a test name means a case.</summary>
    internal static AutomationKeyMapping Confirm(
        Guid id, Guid companyId, Guid projectId, string normalizedTestName, Guid caseId, Guid userId, DateTimeOffset now) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            ProjectId = projectId,
            NormalizedTestName = normalizedTestName,
            CaseId = caseId,
            ConfirmedBy = userId,
            ConfirmedAt = now.UtcDateTime,
        };

    /// <summary>Moves the binding: the name is the company's, so the newest confirmation holds it.</summary>
    internal void Reconfirm(Guid projectId, Guid caseId, Guid userId, DateTimeOffset now)
    {
        ProjectId = projectId;
        CaseId = caseId;
        ConfirmedBy = userId;
        ConfirmedAt = now.UtcDateTime;
    }
}

namespace Tcms.Repository.Persistence;

/// <summary>The Java <c>SuiteCase.of</c>: a case claimed by a suite, with who first added it and when.</summary>
public sealed partial class SuiteCase
{
    /// <param name="companyId">The open company, never a request value.</param>
    public static SuiteCase Of(Guid companyId, Guid suiteId, Guid caseId, Guid? addedBy, DateTimeOffset addedAt) =>
        new()
        {
            CompanyId = companyId,
            SuiteId = suiteId,
            CaseId = caseId,
            AddedBy = addedBy,
            AddedAt = addedAt.UtcDateTime,
        };
}

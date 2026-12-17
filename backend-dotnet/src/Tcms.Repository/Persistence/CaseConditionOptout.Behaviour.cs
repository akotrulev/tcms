namespace Tcms.Repository.Persistence;

/// <summary>A decision to switch off one inherited attachment for one case; keyed on the attachment, so it cascades with it.</summary>
public sealed partial class CaseConditionOptout
{
    public static CaseConditionOptout Of(Guid companyId, Guid caseId, Guid suiteConditionId) =>
        new() { CompanyId = companyId, CaseId = caseId, SuiteConditionId = suiteConditionId };
}

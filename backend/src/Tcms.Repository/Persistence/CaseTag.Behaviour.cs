namespace Tcms.Repository.Persistence;

public sealed partial class CaseTag
{
    public static CaseTag Of(Guid companyId, Guid caseId, string tag) => new() { CompanyId = companyId, CaseId = caseId, Tag = tag };
}

namespace Tcms.Repository.Persistence;

public sealed partial class CaseClassification
{
    public static CaseClassification Of(Guid companyId, Guid caseId, Guid valueId, Guid dimensionId) =>
        new() { CompanyId = companyId, CaseId = caseId, ValueId = valueId, DimensionId = dimensionId };
}

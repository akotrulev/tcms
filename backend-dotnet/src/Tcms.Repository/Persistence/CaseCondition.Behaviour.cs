namespace Tcms.Repository.Persistence;

/// <summary>One condition a case attaches of its own. A row keeps its id across a reorder.</summary>
public sealed partial class CaseCondition
{
    public static CaseCondition Of(Guid id, Guid companyId, Guid caseId, Guid conditionId, string kind, int position) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            CaseId = caseId,
            ConditionId = conditionId,
            Kind = kind,
            Position = position,
        };

    public void MoveTo(int position) => Position = position;
}

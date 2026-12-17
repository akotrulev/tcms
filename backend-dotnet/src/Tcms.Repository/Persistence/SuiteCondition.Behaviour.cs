namespace Tcms.Repository.Persistence;

/// <summary>
/// The Java <c>SuiteCondition</c>'s factory and its one mutator. An attachment keeps its id across a reorder, because
/// <c>case_condition_optout</c> is keyed on it and cascades with it.
/// </summary>
public sealed partial class SuiteCondition
{
    public const string Pre = "PRE";
    public const string Post = "POST";

    /// <param name="companyId">The open company, never a request value.</param>
    public static SuiteCondition Of(Guid id, Guid companyId, Guid suiteId, Guid conditionId, string kind, int position) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            SuiteId = suiteId,
            ConditionId = conditionId,
            Kind = kind,
            Position = position,
        };

    public void MoveTo(int position) => Position = position;
}

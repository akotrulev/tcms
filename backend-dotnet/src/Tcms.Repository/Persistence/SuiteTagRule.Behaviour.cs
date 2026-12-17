namespace Tcms.Repository.Persistence;

/// <summary>The Java <c>SuiteTagRule.of</c>: every live case carrying this tag is in the suite.</summary>
public sealed partial class SuiteTagRule
{
    /// <param name="companyId">The open company, never a request value.</param>
    public static SuiteTagRule Of(Guid companyId, Guid suiteId, string tag) =>
        new()
        {
            CompanyId = companyId,
            SuiteId = suiteId,
            Tag = tag,
        };
}

namespace Tcms.IntegrationTests.Harness;

/// <summary>One NUnit row per fact statement of the recompute, named for the statement, so a failure says which one wrote a column it does not own.</summary>
public static class CaseHealthStatementRows
{
    public static IEnumerable<TestCaseData> All =>
        CaseHealthFlow.Statements.Select(statement => new TestCaseData(statement).SetArgDisplayNames(statement.Name));
}

namespace Tcms.Http;

/// <summary>
/// How an <c>automationKey</c> (<c>TestCase.automationKey</c> in the contract) is spelled — the one
/// speller for the two modules that must agree: <c>repository</c> writes it when a <c>.feature</c> file
/// is imported, and <c>execution</c> builds the same string from a report to find the case. Neither may
/// reference the other, and a second copy of the format that drifts breaks every stored key at once,
/// with no error anywhere — every test simply stops matching.
/// </summary>
public static class AutomationKeys
{
    /// <summary>
    /// The separator: <c>FQCN#method</c>, so a key a person typed from their own test source and one a
    /// report parser assembled join their halves identically.
    /// </summary>
    public const string Separator = "#";

    /// <summary>
    /// <c>&lt;Feature name&gt;#&lt;Scenario name&gt;</c>, both halves verbatim, spaces included. The feature
    /// is what makes it unique: two features may each have a scenario of one name.
    /// </summary>
    public static string Cucumber(string featureName, string scenarioName) => Join(featureName, scenarioName);

    /// <summary>The general form: <c>owner#test</c>, or the test alone when the dialect has no owner.</summary>
    public static string Join(string? owner, string test) =>
        string.IsNullOrWhiteSpace(owner) ? test : owner + Separator + test;
}

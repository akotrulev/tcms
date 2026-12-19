using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Members the contract marks deprecated, read where a test is about what they serve. The suppression is the test's subject:
/// <c>gherkinSource</c> is deprecated and still served for a case whose procedure has no rows (plan 027 Q2).
/// </summary>
public static class DeprecatedFields
{
#pragma warning disable CS0612 // gherkinSource is [Obsolete] in the contract; serving it for an unmigrated case is what is asserted
    /// <summary>The Gherkin source the case carries, null when it carries none.</summary>
    public static string? GherkinSourceOf(TestCase testCase)
    {
        ArgumentNullException.ThrowIfNull(testCase);
        return testCase.GherkinSource;
    }
#pragma warning restore CS0612
}

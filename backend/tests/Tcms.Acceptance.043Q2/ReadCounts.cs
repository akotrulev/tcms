using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Acceptance.Testing;

/// <summary>A <c>testing</c> member's five counts as one value; null when the release serves none.</summary>
public static class ReadCounts
{
    public static (int Passed, int Failed, int Retest, int NotTested, int ToTest)? Of(ReleaseTesting? testing) =>
        testing is null ? null : (testing.Passed, testing.Failed, testing.Retest, testing.NotTested, testing.ToTest);
}

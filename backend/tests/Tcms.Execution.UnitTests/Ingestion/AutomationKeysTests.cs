using Tcms.Execution.Ingestion;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Execution.UnitTests.Ingestion;

/// <summary>
/// One spelling of <c>automationKey</c> between the <c>.feature</c> import and the Cucumber ingestion, checked from the
/// ingestion side — the Java <c>AutomationKeysTest</c>. Drift is silent and total: every result simply stops matching.
/// </summary>
[TestFixture]
public sealed class AutomationKeysTests
{
    /// <summary>The keys the import writes for its feature files, spelled by hand.</summary>
    private static readonly string[] Expected =
    [
        "Orders#Cancel an order",
        "Orders#Refund an order",
        "Payments#Pay by card",
        "Shipping#A large order ships free",
    ];

    private static IReadOnlyList<IngestedResult> Report() => new CucumberReportParser().Parse(
        File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "Ingestion", "report.json")));

    [Test]
    public void Should_BuildTheKeyTheSpellerWrites_When_TheReportIsParsed()
    {
        var results = Report();

        Assert.That(results, Is.Not.Empty);
        Assert.That(
            results.Select(result => result.FullName),
            Is.EqualTo(results.Select(result => AutomationKeys.Cucumber(result.ClassName!, result.Name))));
    }

    [Test]
    public void Should_BuildExactlyTheImportsKeys_When_TheReportIsParsed() =>
        Assert.That(Report().Select(result => result.FullName), Is.EqualTo(Expected));

    [TestCase(null)]
    [TestCase("  ")]
    public void Should_BeTheTestsOwnName_When_TheDialectHasNoClass(string? owner) =>
        Assert.That(
            new IngestedResult(owner, "standalone", IngestedOutcome.PASSED, null, null).FullName, Is.EqualTo("standalone"));
}

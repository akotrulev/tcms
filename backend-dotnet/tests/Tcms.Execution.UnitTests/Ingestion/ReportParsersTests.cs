using Tcms.Execution.Ingestion;
using Tcms.Http.Contract;

namespace Tcms.Execution.UnitTests.Ingestion;

[TestFixture]
public sealed class ReportParsersTests
{
    private static readonly IReportParser[] All =
        [new JUnitReportParser(), new TestNgReportParser(), new AllureReportParser(), new CucumberReportParser()];

    [Test]
    public void Should_RefuseToStart_When_AFormatHasNoParser() =>
        Assert.That(() => new ReportParsers(All.Skip(1)), Throws.TypeOf<InvalidOperationException>());

    [TestCase(2147483647L, 2147483647L)]
    [TestCase(2147483648L, null)]
    [TestCase(-1L, null)]
    public void Should_KeepOnlyADurationAResultCanHold_When_AReportIsParsed(long reported, long? expected)
    {
        var results = new ReportParsers(All).Parse(
            ReportFormat.TESTNG,
            $"<testng-results><test-method name=\"a\" status=\"PASS\" duration-ms=\"{reported}\"/></testng-results>");

        Assert.That(results[0].DurationMs, Is.EqualTo(expected));
    }

    [Test]
    public void Should_LetTheRefusalThrough_When_TheReportIsNotThatDialect() =>
        Assert.That(
            () => new ReportParsers(All).Parse(ReportFormat.CUCUMBER, "{}"), Throws.TypeOf<MalformedReportException>());
}

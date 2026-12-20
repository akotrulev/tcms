using Tcms.Execution.Ingestion;
using Tcms.Http.Contract;

namespace Tcms.Execution.UnitTests.Ingestion;

[TestFixture]
public sealed class IngestionEditTests
{
    private const int MiB = 1024 * 1024;

    private static IngestionBody Body(string? format = "JUNIT", string? report = "<testsuite/>") =>
        new(format, report, null, null, null, null, null, null, null, null);

    private static IReadOnlyDictionary<string, IReadOnlyList<string>> ErrorsOf(IngestionBody? body, string? key = "k") =>
        ((IngestionEdit.Outcome.Invalid)IngestionEdit.Validate(body, key)).Errors;

    [Test]
    public void Should_Proceed_When_TheBodyAndKeyAreSound()
    {
        var outcome = (IngestionEdit.Outcome.Valid)IngestionEdit.Validate(Body("CUCUMBER"), new string('k', 200));

        Assert.That(outcome.Edit.Format, Is.EqualTo(ReportFormat.CUCUMBER));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("  ")]
    public void Should_RequireTheKey_When_NoneIsSent(string? key) =>
        Assert.That(ErrorsOf(Body(), key).Keys, Is.EqualTo(new[] { "Idempotency-Key" }));

    [Test]
    public void Should_RefuseTheKey_When_ItIsLongerThanTheCap() =>
        Assert.That(
            ErrorsOf(Body(), new string('k', 201))["Idempotency-Key"],
            Is.EqualTo(new[] { "Send a key of at most 200 characters." }));

    [Test]
    public void Should_AskForAReportBesideTheKey_When_ThereIsNoBody() =>
        Assert.That(ErrorsOf(null, null).Keys, Is.EqualTo(new[] { "Idempotency-Key", "report" }));

    [TestCase(null)]
    [TestCase("JUNIT5")]
    [TestCase("junit")]
    [TestCase("0")]
    public void Should_RefuseTheFormat_When_ItNamesNoDialect(string? format) =>
        Assert.That(ErrorsOf(Body(format)).Keys, Is.EqualTo(new[] { "format" }));

    [TestCase(null)]
    [TestCase(" \n")]
    public void Should_AskForTheContents_When_TheReportIsBlank(string? report) =>
        Assert.That(ErrorsOf(Body(report: report))["report"], Is.EqualTo(new[] { "Send the report file's contents." }));

    [Test]
    public void Should_CountBytesNotCharacters_When_TheReportIsAtTheCap()
    {
        var atTheCap = new string('é', MiB / 2);

        Assert.Multiple(() =>
        {
            Assert.That(IngestionEdit.Validate(Body(report: atTheCap), "k"), Is.InstanceOf<IngestionEdit.Outcome.Valid>());
            Assert.That(
                ErrorsOf(Body(report: atTheCap + "a"))["report"],
                Is.EqualTo(new[] { "That report is larger than the 1024 KB limit. Post it in parts, one run per part." }));
        });
    }
}

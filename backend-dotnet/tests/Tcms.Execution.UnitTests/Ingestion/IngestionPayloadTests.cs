using Tcms.Execution.Ingestion;
using Tcms.Execution.UnitTests.Runs;
using Tcms.Http.Contract;

namespace Tcms.Execution.UnitTests.Ingestion;

[TestFixture]
public sealed class IngestionPayloadTests
{
    [Test]
    public void Should_ReadBackWhatRecordedNothing_When_APayloadIsWritten()
    {
        var recorded = TestIds.Of(1);
        var written = IngestionPayload.Write(
            [
                new CaseMatch(new IngestedResult("c", "landed", IngestedOutcome.PASSED, 12, null), MatchKinds.AutomationKey, recorded),
                new CaseMatch(new IngestedResult("c", "Elsewhere", IngestedOutcome.FAILED, null, null), MatchKinds.DisplayKey, TestIds.Of(2)),
                new CaseMatch(new IngestedResult(null, "Ghost", IngestedOutcome.ERRORED, null, null), MatchKinds.Unmatched, null),
            ],
            new HashSet<Guid> { recorded });

        Assert.That(
            IngestionPayload.Unmatched(written),
            Is.EqualTo(new[]
            {
                new UnmatchedTest("c#Elsewhere", "c#elsewhere", IngestedOutcome.FAILED),
                new UnmatchedTest("Ghost", "ghost", IngestedOutcome.ERRORED),
            }));
    }

    [TestCase(null)]
    [TestCase(" ")]
    [TestCase("not json")]
    [TestCase("""{"results":{}}""")]
    [TestCase("""{"results":[{"outcome":"FAILED"},{"name":"a","outcome":"EXPLODED"},{"name":"b","outcome":1}]}""")]
    public void Should_AnswerNoNames_When_ThePayloadCannotBeRead(string? stored) =>
        Assert.That(IngestionPayload.Unmatched(stored), Is.Empty);

    [Test]
    public void Should_ServeTheFirstFiftyNamesAndTheTrueTotal_When_MoreAreUnmatched()
    {
        var names = Enumerable.Range(0, 51)
            .Select(number => new UnmatchedTest($"t{number}", $"t{number}", IngestedOutcome.PASSED))
            .ToList();
        var job = Tcms.Execution.Persistence.IngestionJob.Completed(
            TestIds.Of(1), TestIds.Of(2), TestIds.Of(3), null, "ALLURE", "k", "{}", "key", 0, 51, DateTimeOffset.UnixEpoch);

        var view = IngestionViews.Of(job, null, names);

        Assert.Multiple(() =>
        {
            Assert.That(view.Unmatched, Is.EqualTo(names.Take(50)));
            Assert.That(view.UnmatchedCount, Is.EqualTo(51));
            Assert.That(view.ReportUrl, Is.EqualTo($"/api/v1/projects/{TestIds.Of(3):D}/ingestions/{TestIds.Of(1):D}/report"));
        });
    }

    [Test]
    public void Should_ServeNoLink_When_NothingWasStored() =>
        Assert.That(IngestionViews.ReportUrl(TestIds.Of(1), TestIds.Of(2), null), Is.Null);

    [TestCase(ReportFormat.JUNIT, "-junit.xml", "application/xml")]
    [TestCase(ReportFormat.TESTNG, "-testng.xml", "application/xml")]
    [TestCase(ReportFormat.ALLURE, "-allure.json", "application/json")]
    [TestCase(ReportFormat.CUCUMBER, "-cucumber.json", "application/json")]
    public void Should_NameTheDialect_When_AnUploadIsServed(ReportFormat format, string suffix, string contentType) =>
        Assert.That(RawReportDownload.DialectOf(format), Is.EqualTo((suffix, contentType)));
}

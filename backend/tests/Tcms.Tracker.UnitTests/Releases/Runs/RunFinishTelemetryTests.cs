using System.Diagnostics.Metrics;
using Tcms.Http.Contract;
using Tcms.Tracker.Releases.Runs;

namespace Tcms.Tracker.UnitTests.Releases.Runs;

/// <summary>Plan 045: a finished run's issues on <c>tcms.tracker.releases.run_outcomes</c>.</summary>
[TestFixture]
[NonParallelizable]
public sealed class RunFinishTelemetryTests
{
    private static IEnumerable<TestCaseData> Dispositions()
    {
        yield return new TestCaseData(Recording.Record, RunIssueResult.PASS, "recorded pass 1");
        yield return new TestCaseData(
            Recording.Wait(RunWaitingReason.FAILED), RunIssueResult.FAIL, "waiting fail 1");
        yield return new TestCaseData(Recording.Nothing, RunIssueResult.NOT_TESTED, "unchanged not_tested 1");
    }

    [TestCaseSource(nameof(Dispositions))]
    public void Should_CountTheIssueByDispositionAndResult_When_ARunIsFinished(object recording, RunIssueResult result, string counted)
    {
        var measured = new List<string>();
        using var listener = new MeterListener
        {
            InstrumentPublished = static (instrument, meters) =>
            {
                if (instrument.Name == "tcms.tracker.releases.run_outcomes")
                {
                    meters.EnableMeasurementEvents(instrument);
                }
            },
        };
        listener.SetMeasurementEventCallback<long>((_, value, tags, _) =>
        {
            var read = tags.ToArray().ToDictionary(tag => tag.Key, tag => tag.Value);
            measured.Add($"{read["disposition"]} {read["result"]} {value}");
        });
        listener.Start();

        RunFinishService.Count((Recording)recording, result);

        Assert.That(measured, Is.EqualTo(new[] { counted }));
    }
}

using System.Globalization;
using System.Xml.Linq;
using Tcms.Http.Contract;

namespace Tcms.Execution.Ingestion;

/// <summary>Surefire and Ant XML, <c>testsuite/testcase</c> — the Java <c>JUnitReportParser</c>.</summary>
internal sealed class JUnitReportParser : IReportParser
{
    // Most severe first: a case may carry more than one of these.
    private static readonly (string Tag, IngestedOutcome Outcome)[] Markers =
    [
        ("failure", IngestedOutcome.FAILED),
        ("error", IngestedOutcome.ERRORED),
        ("skipped", IngestedOutcome.SKIPPED),
    ];

    public ReportFormat Format => ReportFormat.JUNIT;

    public IReadOnlyList<IngestedResult> Parse(string report)
    {
        var document = ReportXml.Parse(report);
        var cases = document.Named("testcase").ToList();
        if (cases.Count == 0 && !document.Named("testsuite").Any())
        {
            // The wrong dialect, not an empty report: "0 tests" would hide it.
            throw new MalformedReportException("That does not look like a JUnit report — no <testsuite> or <testcase>.");
        }

        var results = new List<IngestedResult>(cases.Count);
        foreach (var testCase in cases)
        {
            if (testCase.Text("name") is not { } name)
            {
                continue;
            }

            var (outcome, message) = VerdictOf(testCase);
            results.Add(new IngestedResult(testCase.Text("classname"), name, outcome, Milliseconds(testCase.Text("time")), message));
        }

        return results;
    }

    private static (IngestedOutcome Outcome, string? Message) VerdictOf(XElement testCase)
    {
        foreach (var (tag, outcome) in Markers)
        {
            if (testCase.ChildrenNamed(tag).FirstOrDefault() is { } marker)
            {
                return (outcome, marker.Message());
            }
        }

        return (IngestedOutcome.PASSED, null);
    }

    /// <summary><c>time</c> is decimal seconds. Unreadable is no duration, not a failed report.</summary>
    private static long? Milliseconds(string? seconds) =>
        double.TryParse(seconds, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && double.IsFinite(value)
            ? (long)Math.Floor((value * 1000) + 0.5)
            : null;
}

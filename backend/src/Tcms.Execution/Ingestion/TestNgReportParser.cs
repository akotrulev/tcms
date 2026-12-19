using System.Globalization;
using System.Xml.Linq;
using Tcms.Http.Contract;

namespace Tcms.Execution.Ingestion;

/// <summary>TestNG's <c>testng-results.xml</c> — the Java <c>TestNgReportParser</c>.</summary>
internal sealed class TestNgReportParser : IReportParser
{
    public ReportFormat Format => ReportFormat.TESTNG;

    public IReadOnlyList<IngestedResult> Parse(string report)
    {
        var document = ReportXml.Parse(report);
        var methods = document.Named("test-method").ToList();
        if (methods.Count == 0 && !document.Named("testng-results").Any())
        {
            throw new MalformedReportException("That does not look like a TestNG report — no <testng-results> or <test-method>.");
        }

        var results = new List<IngestedResult>(methods.Count);
        foreach (var method in methods)
        {
            if (string.Equals(method.Text("is-config"), "true", StringComparison.OrdinalIgnoreCase)
                || method.Text("name") is not { } name)
            {
                continue;
            }

            var owner = method.Ancestors().FirstOrDefault(ancestor => ancestor.Name.LocalName == "class");
            results.Add(new IngestedResult(
                owner?.Text("name"),
                name,
                OutcomeOf(method.Text("status")),
                long.TryParse(method.Text("duration-ms"), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var millis)
                    ? millis
                    : null,
                MessageOf(method)));
        }

        return results;
    }

    /// <summary>A status nobody recognises is never a pass.</summary>
    private static IngestedOutcome OutcomeOf(string? status) => status?.ToUpperInvariant() switch
    {
        "PASS" => IngestedOutcome.PASSED,
        "FAIL" => IngestedOutcome.FAILED,
        "SKIP" => IngestedOutcome.SKIPPED,
        _ => IngestedOutcome.ERRORED,
    };

    /// <summary>The nested <c>message</c> holds the assertion; the exception's own text opens with the stack.</summary>
    private static string? MessageOf(XElement method) =>
        method.ChildrenNamed("exception").FirstOrDefault() is { } exception
            ? exception.ChildrenNamed("message").FirstOrDefault()?.Message() ?? exception.Message()
            : null;
}

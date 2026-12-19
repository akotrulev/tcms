using System.Text;

namespace Tcms.IntegrationTests.Harness;

/// <summary>A one-suite JUnit report, written as the Java test wrote it: each case takes 0.1 seconds, and a failure makes it fail.</summary>
public static class JUnitReportBuilder
{
    /// <summary>One <c>&lt;testcase&gt;</c>.</summary>
    public static string Case(string className, string name, string? failure = null) =>
        $"<testcase classname=\"{className}\" name=\"{name}\" time=\"0.1\">"
        + (failure is null ? string.Empty : $"<failure message=\"{failure}\"/>")
        + "</testcase>";

    /// <summary>The cases in one <c>&lt;testsuite&gt;</c>.</summary>
    public static string Report(params string[] cases) => "<testsuite name=\"s\">" + string.Concat(cases) + "</testsuite>";

    /// <summary>
    /// <paramref name="report"/> with a comment before its end tag that brings it to exactly <paramref name="utf8Bytes"/> bytes of
    /// UTF-8. The padding is two bytes a character, so a cap counted in characters would read the report as half its size.
    /// </summary>
    public static string PaddedTo(string report, int utf8Bytes)
    {
        ArgumentNullException.ThrowIfNull(report);
        const string open = "<!--";
        const string close = "-->";
        const string end = "</testsuite>";
        var spare = utf8Bytes - Encoding.UTF8.GetByteCount(report) - open.Length - close.Length;
        var padding = new string('é', spare / 2) + new string('x', spare % 2);
        return report.Replace(end, open + padding + close + end, StringComparison.Ordinal);
    }
}

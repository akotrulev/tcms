using System.Text.RegularExpressions;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Execution.Ingestion;

/// <summary>One test as a report told it — the Java <c>IngestedResult</c>.</summary>
internal sealed partial record IngestedResult(
    string? ClassName, string Name, IngestedOutcome Outcome, long? DurationMs, string? Message)
{
    /// <summary><c>className#name</c>, the spelling a stored <c>automationKey</c> has.</summary>
    public string FullName => AutomationKeys.Join(ClassName, Name);

    public string NormalizedName => Normalize(FullName);

    /// <summary>
    /// The key a learned mapping is stored under: trimmed, whitespace runs collapsed, lower-cased. The character classes are
    /// the Java's, so both backends read one stored key. Punctuation stays: <c>Order#cancel</c> is not <c>Order cancel</c>.
    /// </summary>
    public static string Normalize(string testName) =>
        WhitespaceRun().Replace(ReportText.Trim(testName), " ").ToLowerInvariant();

    [GeneratedRegex(@"[ \t\n\v\f\r]+", RegexOptions.CultureInvariant)]
    private static partial Regex WhitespaceRun();
}

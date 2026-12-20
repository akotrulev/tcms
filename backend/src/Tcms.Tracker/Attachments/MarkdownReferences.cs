using System.Text.RegularExpressions;

namespace Tcms.Tracker.Attachments;

/// <summary>
/// The files a text names, as <c>attachment:&lt;id&gt;</c> (plan 035 §2). The one parser of the reference form on the server.
/// </summary>
internal static partial class MarkdownReferences
{
    /// <summary>Every id named, once each, in the order first named. The form is lower-case, as the server writes its ids.</summary>
    public static IReadOnlyList<Guid> In(string? text) =>
        string.IsNullOrEmpty(text)
            ? []
            : Reference().Matches(text).Select(match => Guid.Parse(match.Groups[1].Value)).Distinct().ToList();

    [GeneratedRegex("attachment:([0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12})", RegexOptions.CultureInvariant)]
    private static partial Regex Reference();
}

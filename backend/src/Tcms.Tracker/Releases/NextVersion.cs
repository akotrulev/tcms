using System.Globalization;
using System.Text.RegularExpressions;

namespace Tcms.Tracker.Releases;

/// <summary>
/// The version proposed for a stack's next open release (plan 036 D10; F8 calls it at the cut). Pure: the versions already taken in
/// the stack are an argument, so no service is needed to test or to reuse it.
/// </summary>
/// <remarks>
/// <c>[v]MAJOR.MINOR[.PATCH…][-pre][+build]</c> becomes <c>[v]MAJOR.(MINOR+1).0…</c> with the same prefix and segment count and
/// without the suffix; a lone number <c>N</c> becomes <c>N+1</c>; anything else becomes <c>&lt;previous&gt;-next</c>. A result the stack
/// already holds, in any case, is bumped again.
/// </remarks>
internal static partial class NextVersion
{
    /// <summary>The version a stack with no release at all opens with.</summary>
    public const string First = "1.0.0";

    private const string Fallback = "-next";

    /// <returns><paramref name="previous"/> advanced once, then again while the stack holds the result; <see cref="First"/> for a blank one.</returns>
    public static string After(string? previous, IEnumerable<string> taken)
    {
        ArgumentNullException.ThrowIfNull(taken);
        if (string.IsNullOrWhiteSpace(previous))
        {
            return First;
        }

        var held = new HashSet<string>(taken, StringComparer.OrdinalIgnoreCase);
        var candidate = Once(previous.Trim());
        while (held.Contains(candidate))
        {
            candidate = Once(candidate);
        }

        return candidate;
    }

    /// <summary>One step, ignoring what is taken.</summary>
    public static string Once(string previous)
    {
        ArgumentNullException.ThrowIfNull(previous);
        if (LoneNumber().IsMatch(previous))
        {
            return Increment(previous) ?? previous + Fallback;
        }

        var dotted = Dotted().Match(previous);
        if (!dotted.Success)
        {
            return previous + Fallback;
        }

        var segments = dotted.Groups["numbers"].Value.Split('.');
        var minor = Increment(segments[1]);
        if (minor is null)
        {
            return previous + Fallback;
        }

        var rest = segments.Skip(2).Select(_ => "0");
        return dotted.Groups["prefix"].Value + string.Join('.', [segments[0], minor, .. rest]);
    }

    private static string? Increment(string digits) =>
        int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var number) && number < int.MaxValue
            ? (number + 1).ToString(CultureInfo.InvariantCulture)
            : null;

    [GeneratedRegex(@"^\d+$", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex LoneNumber();

    [GeneratedRegex(
        @"^(?<prefix>[vV]?)(?<numbers>\d+(?:\.\d+)+)(?:-[0-9A-Za-z.\-]+)?(?:\+[0-9A-Za-z.\-]+)?$",
        RegexOptions.None,
        matchTimeoutMilliseconds: 1000)]
    private static partial Regex Dotted();
}

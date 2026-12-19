using System.Globalization;
using Tcms.Http.Contract;

namespace Tcms.Reporting;

/// <summary>
/// How a report writes its numbers: once, into the model's text, so the screen and every export say the same. Invariant, so a
/// document does not read differently per host.
/// </summary>
internal static class ReportFigures
{
    public static string Count(long value) => value.ToString(CultureInfo.InvariantCulture);

    /// <summary>One decimal, halves rounded up as Java's <c>%.1f</c> does; an em dash where there is nothing to divide by.</summary>
    public static string Share(long part, long whole) =>
        whole == 0
            ? "—"
            : Math.Round(part * 100m / whole, 1, MidpointRounding.AwayFromZero).ToString("0.0", CultureInfo.InvariantCulture) + "%";

    /// <summary>The noun's ending after a count.</summary>
    public static string Plural(long count) => count == 1 ? "" : "s";

    /// <summary><c>2h 14m 3s</c>, <c>45s</c>, or an em dash where nothing was timed.</summary>
    public static string Duration(long totalMilliseconds)
    {
        if (totalMilliseconds <= 0)
        {
            return "—";
        }

        var seconds = totalMilliseconds / 1000;
        var hours = seconds / 3600;
        var minutes = seconds / 60 % 60;
        var tail = FormattableString.Invariant($"{seconds % 60}s");
        return (hours, minutes) switch
        {
            (0, 0) => tail,
            (0, _) => FormattableString.Invariant($"{minutes}m {tail}"),
            _ => FormattableString.Invariant($"{hours}h {minutes}m {tail}"),
        };
    }

    /// <summary>
    /// Where a status kind's row goes in a breakdown: the kinds' own order, never by count, so two reports compare row by row.
    /// A kind this build does not know goes last, since dropping it would stop the table adding up to the totals.
    /// </summary>
    public static int KindOrder(string kind) => Enum.TryParse<StatusKind>(kind, out var known) ? (int)known : int.MaxValue;
}

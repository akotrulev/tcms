using System.Globalization;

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
}

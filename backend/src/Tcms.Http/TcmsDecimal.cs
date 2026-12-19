using System.Globalization;

namespace Tcms.Http;

/// <summary>
/// The Java <c>BigDecimal</c> arithmetic that money and hours round through (plan 032 D2). <c>decimal</c>'s own rounding
/// goes to even, so <c>0.125</c> hours would be stored as <c>0.12</c> where the Java stores <c>0.13</c>.
/// </summary>
public static class TcmsDecimal
{
    /// <summary>
    /// Java's <c>setScale(scale, RoundingMode.HALF_UP)</c>: a midpoint goes away from zero, and the result carries
    /// exactly <paramref name="scale"/> decimal places, so <c>40</c> at two places is <c>40.00</c>.
    /// </summary>
    public static decimal HalfUp(decimal value, int scale)
    {
        var rounded = Math.Round(value, scale, MidpointRounding.AwayFromZero);

        // A sum carries the larger scale of its terms, which pads; Math.Round never adds places.
        return rounded + new decimal(0, 0, 0, false, (byte)scale);
    }

    /// <summary>
    /// Java's <c>a.divide(b, scale, RoundingMode.HALF_UP)</c>. The quotient is first held to <c>decimal</c>'s 28–29
    /// digits, a cost plan 032 D2 accepts.
    /// </summary>
    /// <exception cref="DivideByZeroException"><paramref name="b"/> is zero.</exception>
    public static decimal DivideHalfUp(decimal a, decimal b, int scale) => HalfUp(a / b, scale);

    /// <summary>
    /// Java's <c>BigDecimal.valueOf(double)</c>: the shortest string that round-trips, parsed. A cast keeps 15
    /// significant digits instead.
    /// </summary>
    /// <exception cref="OverflowException">
    /// The value is infinite or outside <c>decimal</c>'s range. A caller that answers a range refusal for input checks
    /// the <c>double</c> first: <c>BigDecimal</c> has no such limit.
    /// </exception>
    /// <exception cref="FormatException">The value is not a number.</exception>
    public static decimal FromDouble(double value) =>
        decimal.Parse(value.ToString("R", CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture);
}

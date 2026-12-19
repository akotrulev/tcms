using System.Globalization;

namespace Tcms.Http.UnitTests;

/// <summary>
/// The rounding every amount and hour goes through (plan 032 D2). The first table is <c>java.math.RoundingMode</c>'s own
/// for <c>HALF_UP</c>.
/// </summary>
[TestFixture]
public sealed class TcmsDecimalTests
{
    [TestCase(5.5, 6)]
    [TestCase(2.5, 3)]
    [TestCase(1.6, 2)]
    [TestCase(1.1, 1)]
    [TestCase(1.0, 1)]
    [TestCase(-1.0, -1)]
    [TestCase(-1.1, -1)]
    [TestCase(-1.6, -2)]
    [TestCase(-2.5, -3)]
    [TestCase(-5.5, -6)]
    public void Should_RoundAsJavaHalfUp_When_RoundedToAWholeNumber(decimal value, decimal expected) =>
        Assert.That(TcmsDecimal.HalfUp(value, 0), Is.EqualTo(expected));

    [TestCase("40", "40.00")]
    [TestCase("40.5", "40.50")]
    [TestCase("0", "0.00")]
    [TestCase("0.125", "0.13")]
    [TestCase("-0.125", "-0.13")]
    [TestCase("12.34000", "12.34")]
    public void Should_CarryExactlyTwoPlaces_When_RoundedToTwo(string value, string printed) =>
        Assert.That(
            TcmsDecimal.HalfUp(decimal.Parse(value, CultureInfo.InvariantCulture), 2).ToString(CultureInfo.InvariantCulture),
            Is.EqualTo(printed));

    [TestCase(1, 8, 2, "0.13")]
    [TestCase(2, 3, 4, "0.6667")]
    [TestCase(40, 5, 4, "8.0000")]
    [TestCase(-5, 2, 0, "-3")]
    public void Should_DivideToTheScaleHalfUp_When_TwoValuesAreDivided(decimal a, decimal b, int scale, string printed) =>
        Assert.That(TcmsDecimal.DivideHalfUp(a, b, scale).ToString(CultureInfo.InvariantCulture), Is.EqualTo(printed));

    [Test]
    public void Should_Refuse_When_TheDivisorIsZero() =>
        Assert.That(() => TcmsDecimal.DivideHalfUp(1m, 0m, 2), Throws.TypeOf<DivideByZeroException>());

    [Test]
    public void Should_KeepTheWrittenValue_When_ADoubleIsConverted() =>
        Assert.That(TcmsDecimal.FromDouble(0.1), Is.EqualTo(0.1m));

    [TestCase(1.005, "1.005")]
    [TestCase(0.30000000000000004, "0.30000000000000004")]
    [TestCase(0.00001, "0.00001")]
    [TestCase(1E+20, "100000000000000000000")]
    public void Should_KeepTheShortestRoundTripString_When_ADoubleIsConverted(double value, string printed) =>
        Assert.That(TcmsDecimal.FromDouble(value).ToString(CultureInfo.InvariantCulture), Is.EqualTo(printed));

    [Test]
    [SetCulture("de-DE")]
    public void Should_IgnoreTheThreadCulture_When_ADoubleIsConverted() =>
        Assert.That(TcmsDecimal.FromDouble(1.5), Is.EqualTo(1.5m));

    [TestCase(double.NaN, typeof(FormatException))]
    [TestCase(double.PositiveInfinity, typeof(FormatException))]
    [TestCase(1E+30, typeof(OverflowException))]
    public void Should_Refuse_When_NoDecimalHoldsTheValue(double value, Type refusal) =>
        Assert.That(() => TcmsDecimal.FromDouble(value), Throws.TypeOf(refusal));
}

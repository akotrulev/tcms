using System.Text.Json;
using Tcms.Http.Contract;

namespace Tcms.Http.UnitTests;

[TestFixture]
public sealed class TcmsJsonTests
{
    private enum Colour
    {
        DeepRed,
    }

    private sealed record Painted(Colour Colour, DateTimeOffset At, string? Note);

    [TestCase(0L, "2026-12-16T09:30:05Z")]
    [TestCase(1_230_000L, "2026-12-16T09:30:05.123Z")]
    [TestCase(1_234_560L, "2026-12-16T09:30:05.123456Z")]
    [TestCase(1_234_567L, "2026-12-16T09:30:05.123456700Z")]
    public void Should_EndInZ_When_AnInstantIsUtc(long extraTicks, string expected)
    {
        var instant = new DateTimeOffset(2026, 12, 16, 9, 30, 5, TimeSpan.Zero).AddTicks(extraTicks);

        Assert.That(JsonSerializer.Serialize(instant, TcmsJson.Options), Is.EqualTo($"\"{expected}\""));
    }

    [Test]
    public void Should_WriteTheUtcInstant_When_TheValueCarriesAnOffset()
    {
        var instant = new DateTimeOffset(2026, 12, 16, 11, 30, 5, TimeSpan.FromHours(2));

        Assert.That(JsonSerializer.Serialize(instant, TcmsJson.Options), Is.EqualTo("\"2026-12-16T09:30:05Z\""));
    }

    [Test]
    public void Should_ReadAtOffsetZero_When_TheTextCarriesAnOffset()
    {
        var instant = JsonSerializer.Deserialize<DateTimeOffset>("\"2026-12-16T11:30:05+02:00\"", TcmsJson.Options);

        Assert.Multiple(() =>
        {
            Assert.That(instant.Offset, Is.EqualTo(TimeSpan.Zero));
            Assert.That(instant.Hour, Is.EqualTo(9));
        });
    }

    [Test]
    public void Should_WriteEnumsAsStrings_When_TheEnumHasNoConverterOfItsOwn()
    {
        var body = ProblemJson.Serialize(new Painted(Colour.DeepRed, DateTimeOffset.UnixEpoch, null));

        Assert.That(body.GetProperty("colour").GetString(), Is.EqualTo("DeepRed"));
    }

    [Test]
    public void Should_WriteTheContractString_When_TheEnumIsGenerated()
    {
        Assert.That(JsonSerializer.Serialize(ProblemScope.COMPANY, TcmsJson.Options), Is.EqualTo("\"COMPANY\""));
    }

    [Test]
    public void Should_WriteNulls_When_TheTypeIsNotProblem()
    {
        var body = ProblemJson.Serialize(new UserRef(null, "A. Person", "a@b.test", Guid.Empty));

        Assert.That(body.GetProperty("avatarUrl").ValueKind, Is.EqualTo(JsonValueKind.Null));
    }
}

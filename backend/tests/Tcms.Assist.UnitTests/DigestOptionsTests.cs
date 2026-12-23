using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Tcms.Assist.UnitTests;

/// <summary><c>Tcms:Assist:DigestHourUtc</c> (plan 049): its bounds and the two hours the queue works from.</summary>
[TestFixture]
public sealed class DigestOptionsTests
{
    [Test]
    public async Task Should_QueueAtFour_When_NothingIsSet()
    {
        await using var provider = AssistServices.Build();

        var options = provider.GetRequiredService<IOptions<DigestOptions>>().Value;

        Assert.That(options.DigestHourUtc, Is.EqualTo(4));
    }

    [TestCase(0)]
    [TestCase(23)]
    public async Task Should_TakeTheHour_When_ItIsAnHourOfTheDay(int hour)
    {
        await using var provider = AssistServices.Build(Settings(hour));

        var options = provider.GetRequiredService<IOptions<DigestOptions>>().Value;

        Assert.That(options.DigestHourUtc, Is.EqualTo(hour));
    }

    [TestCase(-1)]
    [TestCase(24)]
    public async Task Should_RefuseToStart_When_TheHourIsOutsideTheDayEvenWithAiOff(int hour)
    {
        await using var provider = AssistServices.Build(Settings(hour));

        var validator = provider.GetRequiredService<IStartupValidator>();

        Assert.Throws<OptionsValidationException>(validator.Validate);
    }

    [TestCase("2026-12-17T03:59:59Z", "2026-12-16T04:00:00Z", "2026-12-17T04:00:00Z")]
    [TestCase("2026-12-17T04:00:00Z", "2026-12-17T04:00:00Z", "2026-12-18T04:00:00Z")]
    [TestCase("2026-12-17T23:30:00Z", "2026-12-17T04:00:00Z", "2026-12-18T04:00:00Z")]
    [TestCase("2026-12-17T05:30:00+02:00", "2026-12-16T04:00:00Z", "2026-12-17T04:00:00Z")]
    public void Should_NameTheHoursAroundAnInstant_When_TheHourIsFour(string at, string last, string next)
    {
        var options = new DigestOptions();

        var hours = (options.LastHourAt(Instant(at)), options.NextHourAfter(Instant(at)));

        Assert.That(hours, Is.EqualTo((Instant(last), Instant(next))));
    }

    private static Dictionary<string, string?> Settings(int hour) =>
        new() { ["Tcms:Assist:DigestHourUtc"] = hour.ToString(CultureInfo.InvariantCulture) };

    private static DateTimeOffset Instant(string value) => DateTimeOffset.Parse(value, CultureInfo.InvariantCulture);
}

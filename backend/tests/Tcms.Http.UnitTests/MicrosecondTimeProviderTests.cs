using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Tcms.Http.UnitTests;

/// <summary>
/// The application clock cannot out-resolve the <c>timestamptz</c> columns it stamps. The deterministic half of
/// the Java <c>ClockResolutionTest</c>: a base clock with 100 ns ticks is truncated on every platform, where the
/// integration round trip passes on macOS with or without the truncation.
/// </summary>
[TestFixture]
public sealed class MicrosecondTimeProviderTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 16, 9, 30, 0, TimeSpan.Zero);

    [Test]
    public void Should_DropTheSubMicrosecondTicks_When_TheBaseClockHasThem()
    {
        var clock = new MicrosecondTimeProvider(new FakeTimeProvider(Start.AddTicks(1_234_567)));

        Assert.That(clock.GetUtcNow(), Is.EqualTo(Start.AddTicks(1_234_560)));
    }

    [Test]
    public void Should_KeepTheInstant_When_ItIsAlreadyAWholeMicrosecond()
    {
        var clock = new MicrosecondTimeProvider(new FakeTimeProvider(Start.AddTicks(1_234_560)));

        Assert.That(clock.GetUtcNow(), Is.EqualTo(Start.AddTicks(1_234_560)));
    }

    [Test]
    public void Should_RegisterTheTruncatingClock_When_TheHttpServicesAreAdded()
    {
        using var services = new ServiceCollection().AddTcmsHttp().BuildServiceProvider();

        Assert.That(services.GetRequiredService<TimeProvider>(), Is.TypeOf<MicrosecondTimeProvider>(),
            "an untruncated system clock is the defect, however it is spelled");
    }
}

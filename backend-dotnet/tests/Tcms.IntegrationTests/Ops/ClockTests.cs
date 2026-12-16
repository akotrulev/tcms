using Microsoft.Extensions.DependencyInjection;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Ops;

/// <summary>
/// The host's clock cannot out-resolve the <c>timestamptz</c> columns it stamps: every instant it gives is a whole
/// microsecond, and survives a round trip through Postgres unchanged.
/// Ported from <c>backend/src/test/java/com/tcms/ops/ClockResolutionTest.java</c>.
/// </summary>
/// <remarks>
/// DotnetOnly: the subject is the host's own <see cref="TimeProvider"/> registration, so this fixture starts a host
/// that keeps it rather than the harness's fake clock. The Java's load-bearing assertion — that the bean is the
/// truncated clock, red on any platform — is here "not the untruncated system clock", and with a 100 ns base clock
/// in <c>Tcms.Http.UnitTests</c>' <c>MicrosecondTimeProviderTests</c>, because macOS's clock already lands on whole
/// microseconds and the round trip passes there either way. The Java's one-nanosecond <c>Clock.tick</c> case is a
/// Java API trap with no .NET counterpart.
/// </remarks>
[TestFixture]
[Category("DotnetOnly")]
public sealed class ClockTests : DotnetOnlyTest
{
    private const long TicksPerMicrosecond = 10;

    private TcmsAppFactory? host;

    private TimeProvider HostClock =>
        (host ?? throw new InvalidOperationException("OneTimeSetUp has not started the host.")).Services.GetRequiredService<TimeProvider>();

    [OneTimeSetUp]
    public void StartAHostWithItsProductionClock()
    {
        host = new TcmsAppFactory(Postgres.AppConnectionStringPooled, productionClock: true);
        host.Start();
    }

    [OneTimeTearDown]
    public async Task StopTheHost()
    {
        if (host is not null)
        {
            await host.DisposeAsync();
        }
    }

    [Test]
    public void Should_NotBeTheUntruncatedSystemClock_When_TheHostResolvesItsClock()
    {
        Assert.That(HostClock, Is.Not.SameAs(TimeProvider.System), "an untruncated system clock is the defect, however it is spelled");
    }

    [Test]
    public void Should_StampWholeMicroseconds_When_TheHostsClockIsRead()
    {
        var stamps = Enumerable.Range(0, 500).Select(_ => HostClock.GetUtcNow()).ToList();

        Assert.That(stamps, Has.All.Matches<DateTimeOffset>(stamp => stamp.Ticks % TicksPerMicrosecond == 0),
            "a stamp Postgres cannot store is a stamp that changes when it is read");
    }

    [Test]
    public async Task Should_ReadBackTheSameInstant_When_AHostStampRoundTripsThroughPostgres()
    {
        var stamps = Enumerable.Range(0, 500).Select(_ => HostClock.GetUtcNow()).ToList();

        var readBack = await new TimestampRoundTrip(Connections).RoundTripAsync(stamps, Cancellation);

        Assert.That(readBack, Is.EqualTo(stamps), "what the host returns in memory and what it reads back must be one value");
    }
}

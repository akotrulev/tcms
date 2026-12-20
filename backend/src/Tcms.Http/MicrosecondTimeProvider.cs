namespace Tcms.Http;

/// <summary>
/// The application clock: <paramref name="inner"/>'s wall time truncated to whole microseconds — the resolution of
/// the Postgres <c>timestamptz</c> every instant is written to. The Java <c>TcmsApplication.clock()</c>,
/// <c>Clock.tick(systemUTC(), 1µs)</c>.
/// </summary>
/// <remarks>
/// A <see cref="DateTimeOffset"/> carries 100 ns ticks and Npgsql drops the last digit on write, so an
/// untruncated stamp returned in memory and the same stamp read back are two values (the Java handoff §58: an
/// expiry that moved between calls). macOS's clock already lands on whole microseconds and Linux's does not, so
/// the defect is invisible on one and live on the other. Timestamps and timers are not wall time and pass through.
/// </remarks>
public sealed class MicrosecondTimeProvider(TimeProvider inner) : TimeProvider
{
    private const long TicksPerMicrosecond = TimeSpan.TicksPerMillisecond / 1000;

    public override TimeZoneInfo LocalTimeZone => inner.LocalTimeZone;

    public override long TimestampFrequency => inner.TimestampFrequency;

    public override DateTimeOffset GetUtcNow()
    {
        var now = inner.GetUtcNow();
        return now.AddTicks(-(now.Ticks % TicksPerMicrosecond));
    }

    public override long GetTimestamp() => inner.GetTimestamp();

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) =>
        inner.CreateTimer(callback, state, dueTime, period);
}

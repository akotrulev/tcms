namespace Tcms.Assist;

/// <summary>
/// When the daily project digests are queued (plan 049), bound from <c>Tcms:Assist</c> beside <see cref="AssistOptions"/>
/// and refused on start outside 0–23, with AI off too.
/// </summary>
public sealed class DigestOptions
{
    /// <summary>The hour of the day, in UTC, at which the daily queue runs.</summary>
    public int DigestHourUtc { get; set; } = 4;

    /// <summary>The newest digest hour that is not after <paramref name="now"/>.</summary>
    public DateTimeOffset LastHourAt(DateTimeOffset now)
    {
        var today = new DateTimeOffset(now.UtcDateTime.Date, TimeSpan.Zero).AddHours(DigestHourUtc);
        return today <= now ? today : today.AddDays(-1);
    }

    /// <summary>The first digest hour after <paramref name="now"/>.</summary>
    public DateTimeOffset NextHourAfter(DateTimeOffset now) => LastHourAt(now).AddDays(1);
}

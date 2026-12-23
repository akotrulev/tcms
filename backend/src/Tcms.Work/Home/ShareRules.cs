using Tcms.Http.Contract;

namespace Tcms.Work.Home;

/// <summary>
/// The changes one kind of actor made in one project in one week (its Monday), and how many of them the last 30 days and the
/// project's baseline window hold.
/// </summary>
internal sealed record ShareTally(HomeActorKind Kind, DateOnly Week, int Changes, int Recent, int Baseline);

/// <summary>The share of issue changes AI made (spec 049 <c>## How a change is counted</c>). Pure; every day is UTC.</summary>
internal static class ShareRules
{
    private const int Days = 30;

    private const int WeekCount = 12;

    /// <summary>The instant the last 30 days start at: 30 times 24 hours before <paramref name="now"/>.</summary>
    public static DateTimeOffset RecentStart(DateTimeOffset now) => now.AddHours(-24 * Days);

    /// <summary>The Mondays of the 12 ISO weeks that end with the current one, oldest first.</summary>
    public static IReadOnlyList<DateOnly> WeekStarts(DateTimeOffset now)
    {
        var today = DayOf(now);
        var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        return Enumerable.Range(1 - WeekCount, WeekCount).Select(weeksAway => monday.AddDays(7 * weeksAway)).ToList();
    }

    /// <summary>00:00 UTC of <paramref name="day"/>.</summary>
    public static DateTimeOffset StartOf(DateOnly day) => new(day.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);

    /// <summary>The first 30 days measured, from <paramref name="from"/>: <c>From</c> is in the window and <c>Until</c> is not.</summary>
    public static (DateTimeOffset From, DateTimeOffset Until) BaselineWindow(DateOnly from) =>
        (StartOf(from), StartOf(from.AddDays(Days)));

    /// <summary>
    /// Which of the baseline's 30 days today is, or null once they are over. A first day that is still to come reads as day 1:
    /// it is the database's date, which may be past midnight before this clock is.
    /// </summary>
    public static int? BaselineDay(DateOnly from, DateTimeOffset now)
    {
        var day = DayOf(now).DayNumber - from.DayNumber + 1;
        return day <= Days ? Math.Max(day, 1) : null;
    }

    /// <summary>The share of AI in all changes as a whole percent, a half rounding up; null with no change.</summary>
    public static int? Percent(int ai, int total) => total == 0 ? null : (200 * ai + total) / (2 * total);

    public static ChangeCounts Recent(IReadOnlyCollection<ShareTally> tallies) => CountsOf(tallies, tally => tally.Recent);

    /// <summary>One entry for each of <paramref name="weekStarts"/>, in their order, a week with no change among them.</summary>
    public static IReadOnlyList<ShareWeek> Weeks(IReadOnlyList<DateOnly> weekStarts, IReadOnlyCollection<ShareTally> tallies)
    {
        ArgumentNullException.ThrowIfNull(weekStarts);
        var byWeek = tallies.ToLookup(tally => tally.Week);
        return weekStarts
            .Select(week => new ShareWeek(CountsOf(byWeek[week], tally => tally.Changes), StartOf(week)))
            .ToList();
    }

    /// <summary>The day of the baseline while it is being measured, and its figures once it is over; never both.</summary>
    public static Baseline BaselineOf(DateOnly from, DateTimeOffset now, IReadOnlyCollection<ShareTally> tallies) =>
        BaselineDay(from, now) is { } day
            ? new Baseline(counts: null, day: day)
            : new Baseline(counts: CountsOf(tallies, tally => tally.Baseline), day: null);

    private static DateOnly DayOf(DateTimeOffset instant) => DateOnly.FromDateTime(instant.UtcDateTime);

    private static ChangeCounts CountsOf(IEnumerable<ShareTally> tallies, Func<ShareTally, int> changes)
    {
        var ai = 0;
        var people = 0;
        var automatic = 0;
        foreach (var tally in tallies)
        {
            if (ActorRules.IsAi(tally.Kind))
            {
                ai += changes(tally);
            }
            else if (tally.Kind == HomeActorKind.PERSON)
            {
                people += changes(tally);
            }
            else
            {
                automatic += changes(tally);
            }
        }

        return new ChangeCounts(ai: ai, automatic: automatic, people: people, percent: Percent(ai, ai + people + automatic));
    }
}

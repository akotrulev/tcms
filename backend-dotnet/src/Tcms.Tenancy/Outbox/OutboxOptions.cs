namespace Tcms.Tenancy;

/// <summary>
/// How hard, how often and how long the outbox tries — the Java <c>OutboxProperties</c>, bound from
/// <see cref="SectionName"/> and refused on start by <see cref="OutboxOptionsValidator"/>. Every number is a
/// deployment's policy; the defaults are the Java <c>application.yml</c>'s.
/// </summary>
public sealed class OutboxOptions
{
    public const string SectionName = "Tcms:Outbox";

    /// <summary>The ladder used when <see cref="Backoff"/> configures none: try again soon, then back right off.</summary>
    public static IReadOnlyList<TimeSpan> DefaultBackoff { get; } =
    [
        TimeSpan.FromMinutes(1),
        TimeSpan.FromMinutes(5),
        TimeSpan.FromMinutes(15),
        TimeSpan.FromHours(1),
        TimeSpan.FromHours(6),
    ];

    /// <summary>
    /// Whether <see cref="OutboxDispatcherService"/> runs its loop. Off in a test host that dispatches by hand: a
    /// write on a timer over every company would move state under tests that never mentioned the outbox.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>How long the company loop waits between runs — the floor on how late a delivery can be.</summary>
    public TimeSpan Interval { get; set; } = TimeSpan.FromMinutes(1);

    /// <summary>How many of one company's due events a run takes, so one busy company cannot hold the loop.</summary>
    public int BatchSize { get; set; } = 100;

    /// <summary>How long a claimed delivery may run before the row is due again: the price of a crash.</summary>
    public TimeSpan Lease { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>How many attempts are started before the row is parked <c>FAILED</c>. Counted at the claim.</summary>
    public int MaxAttempts { get; set; } = 8;

    /// <summary>
    /// The wait after each failed attempt, in order; the last rung repeats. Empty means <see cref="DefaultBackoff"/>:
    /// the configuration binder appends to a list it finds filled, so the default cannot live in the list itself.
    /// </summary>
    public IList<TimeSpan> Backoff { get; } = new List<TimeSpan>();

    /// <summary>The wait after failed attempt <paramref name="attempt"/> (1-based); past the ladder's end, its last rung.</summary>
    public TimeSpan BackoffAfter(int attempt)
    {
        IReadOnlyList<TimeSpan> ladder = Backoff.Count == 0 ? DefaultBackoff : [.. Backoff];
        return ladder[Math.Min(Math.Max(attempt, 1), ladder.Count) - 1];
    }
}

namespace Tcms.Assist;

/// <summary>The limits of a run and the retry ladder (plan 039 §2).</summary>
internal static class AiJobRules
{
    public const int MaxAttempts = 3;
    public const int MaxSteps = 30;
    public const int MaxTokens = 200_000;
    public const string LeaseExpired = "lease-expired";
    public const string KeyRejected = "byo_key_rejected";
    public const string KeyUnreadable = "key-unreadable";

    public static readonly TimeSpan Lease = TimeSpan.FromMinutes(15);
    public static readonly TimeSpan RunTime = TimeSpan.FromMinutes(10);

    /// <summary>How long after the <paramref name="attempts"/>th failed run the next may start.</summary>
    public static TimeSpan DelayAfter(int attempts) => TimeSpan.FromMinutes(attempts <= 1 ? 1 : 5);

    /// <summary>The first day of the UTC month <paramref name="now"/> falls in: what a budget counts by.</summary>
    public static DateOnly MonthOf(DateTimeOffset now) => new(now.UtcDateTime.Year, now.UtcDateTime.Month, 1);
}

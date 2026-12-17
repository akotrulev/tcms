using Microsoft.Extensions.Options;

namespace Tcms.Auth.Limits;

/// <summary>
/// The Java <c>RateLimitProperties</c> and <c>UnauthenticatedLimitProperties</c> compact constructors, every failure at
/// once: counts at least one, durations positive, a lock no longer than its cap, and no burst above its per-minute rate —
/// a bucket larger than a minute of refill spends a batch that takes longer than a minute to earn back.
/// </summary>
internal sealed class RateLimitOptionsValidator : IValidateOptions<RateLimitOptions>
{
    private const string Unauthenticated = RateLimitOptions.SectionName + ":Unauthenticated";

    public ValidateOptionsResult Validate(string? name, RateLimitOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var failures = new List<string>();
        Bucket(failures, RateLimitOptions.SectionName, "RequestsPerMinute", options.RequestsPerMinute, "Burst", options.Burst);
        AtLeastOne(failures, RateLimitOptions.SectionName + ":MaxTrackedTokens", options.MaxTrackedTokens);
        AtLeastOne(failures, RateLimitOptions.SectionName + ":SignInAttempts", options.SignInAttempts);
        Positive(failures, RateLimitOptions.SectionName + ":SignInLockout", options.SignInLockout);
        var open = options.Unauthenticated;
        AtLeastOne(failures, Unauthenticated + ":AccountAttempts", open.AccountAttempts);
        Positive(failures, Unauthenticated + ":AccountWindow", open.AccountWindow);
        Positive(failures, Unauthenticated + ":AccountLockout", open.AccountLockout);
        Positive(failures, Unauthenticated + ":MaxLockout", open.MaxLockout);
        if (open.AccountLockout > open.MaxLockout)
        {
            failures.Add($"{Unauthenticated}:AccountLockout ({open.AccountLockout}) must not exceed MaxLockout ({open.MaxLockout}).");
        }

        Bucket(failures, Unauthenticated, "FailedSignInsPerMinute", open.FailedSignInsPerMinute, "FailedSignInBurst", open.FailedSignInBurst);
        Bucket(failures, Unauthenticated, "RouteRequestsPerMinute", open.RouteRequestsPerMinute, "RouteBurst", open.RouteBurst);
        Bucket(failures, Unauthenticated, "TokenRequestsPerMinute", open.TokenRequestsPerMinute, "TokenBurst", open.TokenBurst);
        Bucket(failures, Unauthenticated, "AddressRequestsPerMinute", open.AddressRequestsPerMinute, "AddressBurst", open.AddressBurst);
        AtLeastOne(failures, Unauthenticated + ":MaxTrackedKeys", open.MaxTrackedKeys);
        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    private static void Bucket(List<string> failures, string section, string rateKey, int perMinute, string burstKey, int burst)
    {
        AtLeastOne(failures, $"{section}:{rateKey}", perMinute);
        AtLeastOne(failures, $"{section}:{burstKey}", burst);
        if (burst > perMinute)
        {
            failures.Add($"{section}:{burstKey} ({burst}) must not exceed {section}:{rateKey} ({perMinute}): a bucket larger than "
                         + "one minute of refill spends a batch that takes longer than a minute to earn back.");
        }
    }

    private static void AtLeastOne(List<string> failures, string key, int value)
    {
        if (value < 1)
        {
            failures.Add($"{key} must be at least 1, was {value}.");
        }
    }

    private static void Positive(List<string> failures, string key, TimeSpan value)
    {
        if (value <= TimeSpan.Zero)
        {
            failures.Add($"{key} must be a positive duration, was {value}.");
        }
    }
}

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The limit settings of the two fixtures that need limits other than a default install's — the Java tests'
/// <c>@TestPropertySource</c>, key for key under <c>Tcms:RateLimit</c> (plan 026 Q1, D12). B3 binds its options to
/// these keys; the values are the Java tests' literals, never derived (D5).
/// </summary>
public static class AuthLimitsBinding
{
    /// <summary>The Java <c>SignInLockoutTest</c>'s properties.</summary>
    public static IReadOnlyDictionary<string, string> SignInLockoutSettings { get; } = new Dictionary<string, string>
    {
        ["Tcms:RateLimit:Enabled"] = "true",
        ["Tcms:RateLimit:SignInAttempts"] = "3",
        ["Tcms:RateLimit:SignInLockout"] = "00:15:00",
        ["Tcms:RateLimit:Unauthenticated:AccountAttempts"] = "5",
        ["Tcms:RateLimit:Unauthenticated:FailedSignInsPerMinute"] = "1000",
        ["Tcms:RateLimit:Unauthenticated:FailedSignInBurst"] = "1000",
        ["Tcms:RateLimit:Unauthenticated:TokenRequestsPerMinute"] = "10",
        ["Tcms:RateLimit:Unauthenticated:TokenBurst"] = "5",
    };

    /// <summary>The Java <c>RateLimitTest</c>'s properties: three at once, six a minute.</summary>
    public static IReadOnlyDictionary<string, string> TokenRateLimitSettings { get; } = new Dictionary<string, string>
    {
        ["Tcms:RateLimit:Enabled"] = "true",
        ["Tcms:RateLimit:RequestsPerMinute"] = "6",
        ["Tcms:RateLimit:Burst"] = "3",
    };
}

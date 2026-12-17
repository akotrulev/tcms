using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Tcms.Auth.Limits;

/// <summary>
/// Whether a local sign-in may be verified at all — three bounds checked before any password is hashed, so a refusal
/// costs no bcrypt (the Java <c>SignInGuard</c>).
/// <list type="number">
/// <item><b>Per address</b>, when there is a real one (<see cref="ClientAddress"/>): one source cannot sweep accounts.</item>
/// <item><b>Global</b>: a ceiling on failed sign-ins across every account, which credential stuffing spread thin hits and
/// no per-account count sees. A success hands its slot back, so it counts failures.</item>
/// <item><b>Per account</b>, keyed on the address as typed — counted whether or not anybody has it, so a 429 says nothing
/// about who exists here.</item>
/// </list>
/// Each counts an attempt when it starts; a later bound's refusal hands the earlier ones their attempt back.
/// </summary>
internal sealed class SignInGuard
{
    public const string AccountLimit = "account";
    public const string AddressLimit = "address";
    public const string GlobalLimit = "global";

    /// <summary>Longer than any address RFC 5321 allows, so a key can only be bounded, never confused.</summary>
    private const int MaxAccountKey = 320;

    private readonly RateLimitOptions limits;
    private readonly TimeProvider time;
    private readonly AttemptBackoff<string> accounts;
    private readonly AttemptBackoff<string> addresses;
    private readonly GcraBucket failures;

    public SignInGuard(IOptions<RateLimitOptions> options, TimeProvider time, ILogger<SignInGuard> logger)
    {
        ArgumentNullException.ThrowIfNull(options);
        limits = options.Value;
        this.time = time;
        var open = limits.Unauthenticated;
        accounts = new AttemptBackoff<string>(
            "sign-in account",
            new BackoffPolicy(open.AccountAttempts, open.AccountWindow, open.AccountLockout, open.MaxLockout),
            time,
            open.MaxTrackedKeys,
            logger);
        addresses = new AttemptBackoff<string>(
            "sign-in address",
            new BackoffPolicy(
                limits.SignInAttempts,
                limits.SignInLockout,
                limits.SignInLockout < open.MaxLockout ? limits.SignInLockout : open.MaxLockout,
                open.MaxLockout),
            time,
            open.MaxTrackedKeys,
            logger);
        failures = new GcraBucket(open.FailedSignInBurst, open.FailedSignInsPerMinute);
    }

    /// <param name="email">The address as submitted — normalised here, and never looked up.</param>
    /// <param name="addressKey"><see cref="ClientAddress.KeyOf"/>; null when the request carries no client address.</param>
    public SignInAdmission Admit(string? email, string? addressKey)
    {
        if (!limits.Enabled)
        {
            return new SignInAdmitted(new SignInPass(static () => { }));
        }

        var address = addressKey is null ? null : addresses.Acquire(addressKey);
        if (address is { Decision: { Allowed: false, RetryAfter: { } addressWait } })
        {
            return new SignInRefused(addressWait, AddressLimit);
        }

        var ceiling = failures.Spend(time.GetUtcNow().ToUnixTimeMilliseconds());
        if (ceiling is { Allowed: false, RetryAfter: { } globalWait })
        {
            address?.Release();
            return new SignInRefused(globalWait, GlobalLimit);
        }

        var accountKey = AccountKey(email);
        var account = accounts.Acquire(accountKey);
        if (account.Decision is { Allowed: false, RetryAfter: { } accountWait })
        {
            failures.Refund();
            address?.Release();
            return new SignInRefused(accountWait, AccountLimit);
        }

        return new SignInAdmitted(new SignInPass(() =>
        {
            failures.Refund();
            address?.Release();
            accounts.Succeeded(accountKey);
        }));
    }

    internal static string AccountKey(string? email)
    {
        var key = (email ?? string.Empty).Trim().ToLowerInvariant();
        return key.Length > MaxAccountKey ? key[..MaxAccountKey] : key;
    }
}

using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Dtos;

namespace Tcms.IntegrationTests.Auth;

/// <summary>
/// The unauthenticated limits over HTTP — per account, per real client address and per invitation token —
/// answered <c>429</c> with <c>Retry-After</c>. Ported from <c>backend/src/test/java/com/tcms/auth/SignInLockoutTest.java</c>.
/// </summary>
/// <remarks>
/// <para>DotnetOnly (plan 026 D12): the Java test ran under its own <c>@TestPropertySource</c> (3 address attempts, a
/// global ceiling of 1000) and set each request's remote address; the compose stack runs the defaults (10, 20) and
/// sees every caller as the Docker gateway. So this fixture has its own host with those settings
/// (<see cref="AuthLimitsBinding.SignInLockoutSettings"/>) and the <see cref="ClientAddressSeam"/>.</para>
/// <para>Every limit value is the Java test's literal (D5). The arithmetic — unlock, doubling, the cap — is
/// B3's unit tests' (<c>AttemptBackoffTest</c>, <c>SignInGuardTest</c>); this asserts the wiring and the answer.</para>
/// </remarks>
[TestFixture]
[Category("DotnetOnly")]
public sealed class SignInLockoutTests : DotnetOnlyTest
{
    private const string Password = "correct-horse-battery";
    private const string WrongPassword = "wrong-password-entirely";

    private TcmsAppFactory? host;
    private ApiClient? api;

    private ApiClient Http => api ?? throw new InvalidOperationException("OpenTheClient has not run.");

    [OneTimeSetUp]
    public void StartAHostWithTheTestsLimits()
    {
        host = new TcmsAppFactory(
            Postgres.AppConnectionStringPooled,
            builder =>
            {
                foreach (var (key, value) in AuthLimitsBinding.SignInLockoutSettings)
                {
                    builder.UseSetting(key, value);
                }

                builder.ConfigureTestServices(services => services.AddSingleton<IStartupFilter, ClientAddressSeam>());
            });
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

    [SetUp]
    public void OpenTheClient()
    {
        api = ApiClient.ForDotnet((host ?? throw new InvalidOperationException("No host.")).CreateClient());
    }

    [TearDown]
    public void CloseTheClient()
    {
        api?.Dispose();
    }

    [Test]
    public async Task Should_LockTheAccountAndNotTheInstance_When_OneAccountGetsTenWrongPasswords()
    {
        var victim = await Seed.ProvisionedAdminAsync("Lockout Victim", Password, Cancellation);
        var colleague = await Seed.ProvisionedAdminAsync("Lockout Colleague", Password, Cancellation);
        var wrong = new LoginRequestDto { Email = victim.Email, Password = WrongPassword };

        var told = await Http.Auth.LoginEachRawAsync(Enumerable.Repeat(wrong, 5).ToList(), null, Cancellation);
        var locked = await Http.Auth.LoginEachRawAsync(Enumerable.Repeat(wrong, 5).ToList(), null, Cancellation);
        var right = LimitRefusal.From(await Http.Auth.LoginRawAsync(new LoginRequestDto { Email = victim.Email, Password = Password }, Cancellation));
        var other = await Http.Auth.LoginRawAsync(new LoginRequestDto { Email = colleague.Email, Password = Password }, Cancellation);
        var refusals = locked.Select(LimitRefusal.From).Append(right).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(told.Select(response => response.StatusCode), Is.All.EqualTo(HttpStatusCode.Unauthorized), "attempts 1-5");
            Assert.That(told.Select(response => response.Content), Is.All.Empty, "a wrong password is still told nothing");
            Assert.That(refusals.Select(refusal => refusal.Status), Is.All.EqualTo(HttpStatusCode.TooManyRequests),
                "attempts 6-10, then the right password");
            Assert.That(refusals.Select(refusal => refusal.RetryAfterSeconds), Is.All.InRange(1, 15 * 60), "Retry-After is always present");
            Assert.That(refusals.Select(refusal => refusal.ContentType), Is.All.StartsWith("application/problem+json"));
            Assert.That(refusals.Select(refusal => refusal.Body), Is.All.Contains("Too many sign-in attempts"));
            Assert.That(refusals.Select(refusal => refusal.Body), Is.All.Not.Contains("account"), "names no account");
            Assert.That(refusals.Select(refusal => refusal.Body), Is.All.Not.Contains("address"), "names no address");
            Assert.That(other.StatusCode, Is.EqualTo(HttpStatusCode.OK), "the lock is on the account, not the instance");
        });
    }

    [Test]
    public async Task Should_LockAnUnknownAddressExactlyLikeARealAccount_When_EachGetsSixWrongPasswords()
    {
        var real = await Seed.ProvisionedAdminAsync("Lockout Real", Password, Cancellation);
        var nobody = $"nobody-{Ids.NewId():N}@lockout-unknown.test";

        var realAttempts = await Http.Auth.LoginEachRawAsync(
            Enumerable.Repeat(new LoginRequestDto { Email = real.Email, Password = WrongPassword }, 6).ToList(), null, Cancellation);
        var nobodyAttempts = await Http.Auth.LoginEachRawAsync(
            Enumerable.Repeat(new LoginRequestDto { Email = nobody, Password = WrongPassword }, 6).ToList(), null, Cancellation);
        var realLocked = LimitRefusal.From(realAttempts[^1]);
        var nobodyLocked = LimitRefusal.From(nobodyAttempts[^1]);

        Assert.Multiple(() =>
        {
            Assert.That(realLocked.Status, Is.EqualTo(HttpStatusCode.TooManyRequests), "the real account");
            Assert.That(nobodyLocked.Status, Is.EqualTo(HttpStatusCode.TooManyRequests), "the unknown address");
            Assert.That(realLocked.RetryAfterSeconds, Is.InRange(1, 15 * 60), "the real account");
            Assert.That(nobodyLocked.RetryAfterSeconds, Is.InRange(1, 15 * 60), "the unknown address");
            Assert.That(nobodyLocked.HeaderNames, Is.EqualTo(realLocked.HeaderNames), "a 429 reveals nothing in its headers");
            Assert.That(nobodyLocked.Body, Is.EqualTo(realLocked.Body), "a 429 reveals nothing in its body");
        });
    }

    [Test]
    public async Task Should_RefuseOneSourceSweepingAccounts_When_ItReachesTheAddressLimit()
    {
        var sweep = Enumerable.Range(0, 4)
            .Select(attempt => new LoginRequestDto { Email = $"sweep{attempt}-{Ids.NewId():N}@lockout-address.test", Password = "guess" })
            .ToList();

        var fromOneAddress = await Http.Auth.LoginEachRawAsync(sweep, "203.0.113.9", Cancellation);
        var fromAnother = await Http.Auth.LoginFromRawAsync(sweep[^1], "198.51.100.4", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(fromOneAddress.Take(3).Select(response => response.StatusCode), Is.All.EqualTo(HttpStatusCode.Unauthorized),
                "the first three");
            Assert.That(LimitRefusal.From(fromOneAddress[^1]).Status, Is.EqualTo(HttpStatusCode.TooManyRequests), "the fourth");
            Assert.That(LimitRefusal.From(fromOneAddress[^1]).RetryAfterSeconds, Is.InRange(1, 15 * 60), "the fourth");
            Assert.That(fromAnother.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized),
                "another address is unaffected, and so is the account the refused try named");
        });
    }

    [Test]
    public async Task Should_StandTheAddressLimitAside_When_EveryCallerIsLoopback()
    {
        var logins = Enumerable.Range(0, 4)
            .Select(attempt => new LoginRequestDto { Email = $"loop{attempt}-{Ids.NewId():N}@lockout-loopback.test", Password = "guess" })
            .ToList();

        var responses = await Http.Auth.LoginEachRawAsync(logins, "127.0.0.1", Cancellation);

        Assert.That(responses.Select(response => response.StatusCode), Is.All.EqualTo(HttpStatusCode.Unauthorized),
            "four failures from 'one address' that is really everybody behind a proxy without PROXY protocol");
    }

    [Test]
    public async Task Should_AnswerTooManyWithRetryAfter_When_OneInvitationTokenPassesItsBurst()
    {
        var invitationToken = $"not-a-real-token-{Ids.NewId():N}";

        var withinBurst = await Http.Auth.PreviewInvitationRepeatedlyRawAsync(invitationToken, 5, Cancellation);
        var refused = LimitRefusal.From(await Http.Auth.PreviewInvitationRawAsync(invitationToken, Cancellation));

        Assert.Multiple(() =>
        {
            Assert.That(withinBurst.Select(response => response.StatusCode), Is.All.EqualTo(HttpStatusCode.NotFound), "the burst");
            Assert.That(refused.Status, Is.EqualTo(HttpStatusCode.TooManyRequests));
            Assert.That(refused.RetryAfterSeconds, Is.Positive);
            Assert.That(refused.ContentType, Does.StartWith("application/problem+json"));
        });
    }
}

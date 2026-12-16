using Tcms.Auth;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Auth;

/// <summary>
/// The only deleter <c>sso_login_attempt</c> has: attempts expired beyond the grace leave, the freshly expired and the
/// live stay. Ported from <c>backend/src/test/java/com/tcms/auth/SsoLoginAttemptPurgeTest.java</c>; drives
/// <see cref="ISsoLoginAttemptPurge"/> (B4) once, as the job would, rather than waiting for its schedule.
/// </summary>
/// <remarks>
/// DotnetOnly: it calls the job. Times are the host's fake clock (<see cref="TcmsAppFactory.Time"/>); the grace is the
/// Java <c>SsoLoginAttemptPurge.GRACE</c>, one hour. Assertions are by id, so another fixture's rows cannot fail this one.
/// </remarks>
[TestFixture]
[Category("DotnetOnly")]
public sealed class SsoLoginAttemptPurgeTests : DotnetOnlyTest
{
    private static readonly TimeSpan Grace = TimeSpan.FromHours(1);

    private Guid company;
    private Guid provider;

    private FederationFlow Flow => new(App);

    private FederationProbe Federation => new(Postgres.OwnerConnectionString);

    [SetUp]
    public async Task SeedAProvider()
    {
        company = await Seed.CompanyAsync(Cancellation);
        provider = await Seed.OidcProviderAsync(
            company, "https://idp.purge.test", "tcms-client", "purge-secret", App.ProviderSecretKey, enabled: false, Cancellation);
    }

    [Test]
    public async Task Should_DeleteOnlyWhatExpiredBeyondTheGrace_When_ThePurgeRuns()
    {
        var now = App.Time.GetUtcNow();
        var longDead = await Seed.SsoLoginAttemptAsync(company, provider, now, now - Grace - TimeSpan.FromSeconds(60), null, Cancellation);
        var freshlyExpired = await Seed.SsoLoginAttemptAsync(company, provider, now, now - TimeSpan.FromSeconds(60), null, Cancellation);
        var live = await Seed.SsoLoginAttemptAsync(company, provider, now, now + TimeSpan.FromSeconds(300), null, Cancellation);

        await Flow.PurgeExpiredAttemptsAsync(Cancellation);

        var longDeadKept = await Federation.SsoLoginAttemptExistsAsync(longDead, Cancellation);
        var freshlyExpiredKept = await Federation.SsoLoginAttemptExistsAsync(freshlyExpired, Cancellation);
        var liveKept = await Federation.SsoLoginAttemptExistsAsync(live, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(longDeadKept, Is.False, "expired beyond the grace: the row the table would otherwise keep forever");
            Assert.That(freshlyExpiredKept, Is.True, "within the grace: the one trace of a sign-in somebody may still be chasing");
            Assert.That(liveKept, Is.True, "live");
        });
    }

    [Test]
    public async Task Should_DeleteAConsumedAttempt_When_ItsExpiryIsBeyondTheGrace()
    {
        var now = App.Time.GetUtcNow();
        var consumed = await Seed.SsoLoginAttemptAsync(company, provider, now, now - Grace - TimeSpan.FromSeconds(60), now, Cancellation);

        await Flow.PurgeExpiredAttemptsAsync(Cancellation);

        Assert.That(await Federation.SsoLoginAttemptExistsAsync(consumed, Cancellation), Is.False, "it leaves by the same door");
    }
}

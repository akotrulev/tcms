using System.Net;
using Microsoft.AspNetCore.Hosting;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Auth;

/// <summary>
/// The rate limit as a caller meets it: per API token and only a token, before routing, and refused with a
/// <c>Retry-After</c> the body repeats. Ported from <c>backend/src/test/java/com/tcms/auth/RateLimitTest.java</c>.
/// </summary>
/// <remarks>
/// <para>DotnetOnly (plan 026 D12): the Java test ran with its own tiny limits (burst 3, six a minute); the compose
/// stack runs production's (burst 120, 600 a minute), whose <c>Retry-After</c> would be one second, not the Java's
/// 5–10. So this fixture has its own host with the Java's settings
/// (<see cref="AuthLimitsBinding.TokenRateLimitSettings"/>), and the band is the Java's literal (D5). The arithmetic is
/// B3's unit tests' (<c>TokenRateLimiterTest</c>).</para>
/// <para>The project-scoped read is <c>GET /projects/{projectId}</c> and the refused write an issue request, where the
/// Java used <c>/projects/{projectId}/cases</c> (plan 027's): the subject is the limiter, not the cases.</para>
/// </remarks>
[TestFixture]
[Category("DotnetOnly")]
public sealed class RateLimitTests : DotnetOnlyTest
{
    private const string Password = "correct-horse-battery";

    private TcmsAppFactory? host;
    private ApiClient? api;
    private Guid project;
    private string session = string.Empty;

    private ApiClient Http => api ?? throw new InvalidOperationException("OpenTheClient has not run.");

    [OneTimeSetUp]
    public void StartAHostWithTheTestsLimits()
    {
        host = new TcmsAppFactory(
            Postgres.AppConnectionStringPooled,
            builder =>
            {
                foreach (var (key, value) in AuthLimitsBinding.TokenRateLimitSettings)
                {
                    builder.UseSetting(key, value);
                }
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
    public async Task SeedAnAdminAndAProject()
    {
        api = ApiClient.ForDotnet((host ?? throw new InvalidOperationException("No host.")).CreateClient());
        var admin = await Seed.ProvisionedAdminAsync("A. Admin", Password, Cancellation);
        project = await Seed.ProjectAsync(admin.CompanyId, "ACR", Cancellation);
        session = await Http.Auth.SessionForAsync(admin, Cancellation);
    }

    [TearDown]
    public void CloseTheClient()
    {
        api?.Dispose();
    }

    [Test]
    public async Task Should_RefuseAndSayHowLongToWait_When_ATokenReachesItsCeiling()
    {
        var secret = (await Http.ApiTokens(session).IssueForCiAsync(project, Cancellation)).Secret;

        var burst = await Http.Projects(secret).GetRawRepeatedlyAsync(project, 3, Cancellation);
        var response = await Http.Projects(secret).GetRawAsync(project, Cancellation);
        var refused = LimitRefusal.From(response);

        Assert.Multiple(() =>
        {
            Assert.That(burst.Select(answer => answer.StatusCode), Is.All.EqualTo(HttpStatusCode.OK), "the burst of three");
            Assert.That(refused.Status, Is.EqualTo(HttpStatusCode.TooManyRequests), "the fourth");
            Assert.That(refused.ContentType, Does.StartWith("application/problem+json"), "a filter's refusal included");
            Assert.That(refused.RetryAfterSeconds, Is.InRange(5, 10),
                "six a minute is a permit every ten seconds, less what the burst took: a band, not a constant");
        });
        var problem = ApiClient.Deserialize<Problem>(response);
        Assert.Multiple(() =>
        {
            Assert.That(problem.Status, Is.EqualTo(429));
            Assert.That(problem.Type, Is.EqualTo("about:blank"));
            Assert.That(problem.Detail, Does.Contain($"Wait {refused.RetryAfterSeconds} second"),
                "the prose and the header name the same wait, or the CLI and a model sleep for different lengths");
        });
    }

    [Test]
    public async Task Should_LeaveASecondTokenUntouched_When_OneTokenIsRefused()
    {
        var noisy = (await Http.ApiTokens(session).IssueForCiAsync(project, Cancellation)).Secret;
        var quiet = (await Http.ApiTokens(session).IssueForCiAsync(project, Cancellation)).Secret;

        await Http.Projects(noisy).GetRawRepeatedlyAsync(project, 4, Cancellation);
        var noisyAfter = await Http.Projects(noisy).GetRawAsync(project, Cancellation);
        var quietAfter = await Http.Projects(quiet).GetRawAsync(project, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(noisyAfter.StatusCode, Is.EqualTo(HttpStatusCode.TooManyRequests), "the noisy token");
            Assert.That(quietAfter.StatusCode, Is.EqualTo(HttpStatusCode.OK),
                "same company, owner and role: the bucket is per credential, not per company");
        });
    }

    [Test]
    public async Task Should_NeverCountASession_When_ThePersonClicksQuickly()
    {
        var answers = await Http.Projects(session).GetRawRepeatedlyAsync(project, 10, Cancellation);

        Assert.That(answers.Select(answer => answer.StatusCode), Is.All.EqualTo(HttpStatusCode.OK),
            "well past the token ceiling: a limiter keyed on the subject would refuse the SPA");
    }

    [Test]
    public async Task Should_RefuseAWriteBeforeAnyHandler_When_TheTokenIsPastItsCeiling()
    {
        var secret = (await Http.ApiTokens(session).IssueForCiAsync(project, Cancellation)).Secret;
        await Http.Projects(secret).GetRawRepeatedlyAsync(project, 3, Cancellation);

        var refused = await Http.ApiTokens(secret).IssueRawAsync(
            new ApiTokenInput(null, "never created", project, RoleIds.AutomationService), Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.TooManyRequests), refused.Content);
        Assert.That(refused.Content, Does.Contain("Nothing was changed"), "so a client may say so and retry the write");
    }
}

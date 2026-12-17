using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Auth;

/// <summary>
/// The status and shape a caller is given when the container, not a handler, refuses — an unreadable body, an
/// unmapped path, a wrong method — and that an API token keeps its identity through it, so a 4xx stays that 4xx
/// rather than becoming "your credential was not accepted". Ported from
/// <c>backend/src/test/java/com/tcms/auth/ErrorDispatchStatusTest.java</c>.
/// </summary>
/// <remarks>
/// <para>Over a real socket on Java, which is what the Java test needed (MockMvc runs no ERROR dispatch).</para>
/// <para>The Java provoked these on <c>/projects/{projectId}/cases</c> and <c>/suites</c>, plan 027's to port; here
/// they are provoked on this plan's operations (plan 026 D12): the unreadable body is an issue request whose
/// <c>expiresAt</c> is no instant (the Java's was an unknown enum value), the wrong method is <c>DELETE
/// /me/permissions</c>, and the controller's own bodiless 404 is an unknown project.</para>
/// </remarks>
[TestFixture]
[Category("BothBackends")]
public sealed class ErrorDispatchStatusTests : BothBackendsTest
{
    private const string Password = "correct-horse-battery";

    private Guid project;
    private string session = string.Empty;
    private string token = string.Empty;

    private string UnreadableIssue =>
        $$"""{"name":"t","roleId":"{{RoleIds.AutomationService}}","projectId":"{{project}}","expiresAt":"not-an-instant"}""";

    [SetUp]
    public async Task SeedACompanyAndIssueAToken()
    {
        var admin = await Seed.ProvisionedAdminAsync("A. Admin", Password, Cancellation);
        project = await Seed.ProjectAsync(admin.CompanyId, "ACE", Cancellation);
        session = await Api.Auth.SessionForAsync(admin, Cancellation);
        token = (await Api.ApiTokens(session).IssueForCiAsync(project, Cancellation)).Secret;
    }

    [Test]
    public async Task Should_AnswerBadRequest_When_ATokensBodyIsUnreadable()
    {
        var response = await Api.ApiTokens(token).IssueRawAsync(UnreadableIssue, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest),
            $"401 would tell the caller to replace a credential that is working: {response.Content}");
    }

    [Test]
    public async Task Should_AnswerTheSameBadRequest_When_ASessionSendsTheUnreadableBody()
    {
        var response = await Api.ApiTokens(session).IssueRawAsync(UnreadableIssue, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), $"the two ways in agree: {response.Content}");
    }

    [Test]
    public async Task Should_AnswerNotFound_When_ATokenAsksForAnUnmappedPath()
    {
        var response = await Api.Operations(token).SendRawAsync(Method.Get, "/api/v1/no-such-thing", Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "the URL is bad, not the credential");
    }

    [Test]
    public async Task Should_AnswerMethodNotAllowed_When_ATokenUsesAWrongMethod()
    {
        var response = await Api.Operations(token).SendRawAsync(Method.Delete, "/api/v1/me/permissions", Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.MethodNotAllowed), response.Content);
    }

    [Test]
    public async Task Should_StillAnswerUnauthorized_When_TheCredentialReallyIsBad()
    {
        var response = await Api.Projects(SecretMint.ApiTokenPrefix + "not-a-real-secret").GetRawAsync(project, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized),
            "re-authenticating on the error path must not make an unknown secret authenticate");
    }

    [Test]
    public async Task Should_AnswerAProblemNotTheContainersShape_When_TheBodyIsUnreadable()
    {
        var refusal = await Api.ApiTokens(token).IssueRawAsync(UnreadableIssue, Cancellation);

        Assert.That(refusal.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refusal.Content);
        var problem = ApiClient.Deserialize<Problem>(refusal);
        Assert.Multiple(() =>
        {
            Assert.That(refusal.ContentType, Is.EqualTo("application/problem+json"), "every refusal, the container's too");
            Assert.That(refusal.Content, Does.Not.Contain("\"timestamp\""), "the container's shape is gone entirely");
            Assert.That(refusal.Content, Does.Not.Contain("\"path\""), "path echoes the request back");
            Assert.That(refusal.Content, Does.Not.Contain("\"instance\""), "instance is path under another name");
            Assert.That(problem.Type, Is.EqualTo("about:blank"));
            Assert.That(problem.Status, Is.EqualTo(400));
            Assert.That(problem.Title, Is.Not.Empty);
            Assert.That(problem.Detail, Is.Not.Empty, "detail is what @tcms/cli prints and a model acts on");
        });
    }

    [Test]
    public async Task Should_CarryNoInstance_When_AControllerComposesTheRefusal()
    {
        var refusal = await Api.ApiTokens(token).IssueRawAsync(
            new ApiTokenInput(null, "nope", project, RoleIds.AutomationService), Cancellation);

        Assert.That(refusal.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden),
            $"the fixture must reach a controller-written refusal, not a 401 or a 404: {refusal.Content}");
        var problem = ApiClient.Deserialize<Problem>(refusal);
        Assert.Multiple(() =>
        {
            Assert.That(refusal.Content, Does.Not.Contain("\"instance\""), "a refusal does not hand back the URL just sent");
            Assert.That(problem.Detail, Is.Not.Empty, "it still says what the caller cannot do");
        });
    }

    [Test]
    public async Task Should_CurateTheDetail_When_TheBodyIsUnreadable()
    {
        var refusal = await Api.ApiTokens(token).IssueRawAsync(UnreadableIssue, Cancellation);

        Assert.That(refusal.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refusal.Content);
        var problem = ApiClient.Deserialize<Problem>(refusal);
        Assert.Multiple(() =>
        {
            Assert.That(problem.Detail, Does.Not.Contain("com.tcms"));
            Assert.That(problem.Detail, Does.Not.Contain("com.fasterxml"));
            Assert.That(problem.Detail, Does.Not.Contain("Exception"));
            Assert.That(problem.Detail, Does.Not.Contain("java.time"), "the parser's own type names are not the caller's business");
            Assert.That(problem.Detail, Does.Not.Contain("System."), "the parser's own type names are not the caller's business");
        });
    }

    [Test]
    public async Task Should_ShapeAnUnmappedPathAndAWrongMethodAsProblems_When_ATokenMeetsThem()
    {
        var unmapped = await Api.Operations(token).SendRawAsync(Method.Get, "/api/v1/no-such-thing", Cancellation);
        var wrongMethod = await Api.Operations(token).SendRawAsync(Method.Delete, "/api/v1/me/permissions", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(unmapped.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), unmapped.Content);
            Assert.That(wrongMethod.StatusCode, Is.EqualTo(HttpStatusCode.MethodNotAllowed), wrongMethod.Content);
        });
        var unmappedProblem = ApiClient.Deserialize<Problem>(unmapped);
        var wrongMethodProblem = ApiClient.Deserialize<Problem>(wrongMethod);
        Assert.Multiple(() =>
        {
            Assert.That(unmappedProblem.Status, Is.EqualTo(404));
            Assert.That(unmappedProblem.Detail, Is.Not.Empty, "unmapped");
            Assert.That(wrongMethodProblem.Status, Is.EqualTo(405));
            Assert.That(wrongMethodProblem.Detail, Is.Not.Empty, "wrong method");
        });
    }

    [Test]
    public async Task Should_StayBodiless_When_AControllerAnswersItsOwnNotFound()
    {
        var response = await Api.Projects(token).GetRawAsync(Ids.NewId(), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That(response.Content, Is.Empty,
            "ungranted, another company's and absent answer alike and with no body (§6t): an explained 404 is an oracle");
    }
}

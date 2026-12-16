using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Ops;

/// <summary>
/// A path under <c>/api/v1</c> with no operation answers <c>404</c> with the container's <c>Problem</c> — the body
/// the contract's <c>Problem</c> schema describes, word for word the Java <c>ProblemErrorAttributes</c> one
/// (plan 025 §6, D22). Asked by a signed-in caller: the Java refuses an anonymous request to any non-public path
/// with a bodiless <c>401</c> before routing, so only a session reaches the 404 (plan 025 D33).
/// </summary>
[TestFixture]
[Category("BothBackends")]
public sealed class UnknownPathTests : BothBackendsTest
{
    private string token = string.Empty;

    [OneTimeSetUp]
    public async Task SignIn()
    {
        using var api = NewClient();
        token = await SessionTokenProvider.SignInAsync(Suite.Target, Seed, api, Cancellation);
    }

    [TestCase("/api/v1/q2-no-such-operation")]
    [TestCase("/api/v1/q2-no-such-operation/with/depth")]
    public async Task Should_AnswerNotFoundWithTheContainersProblem_When_APathHasNoOperation(string path)
    {
        var response = await Api.UnmappedPaths(token).GetRawAsync(path, Cancellation);
        await TestContext.Out.WriteLineAsync(response.Content);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), $"GET {path}");
        var problem = ApiClient.Deserialize<Problem>(response);
        Assert.Multiple(() =>
        {
            Assert.That(problem.Type, Is.EqualTo("about:blank"));
            Assert.That(problem.Title, Is.EqualTo("No such endpoint"));
            Assert.That(problem.Status, Is.EqualTo(404));
            Assert.That(problem.Detail, Is.EqualTo(
                "There is no operation at this path. Check the method and the path against the API contract."));
            Assert.That(problem.Errors, Is.Null, "no member of a refusal echoes the request");
        });
    }
}

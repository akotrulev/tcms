using System.Net;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Auth;

/// <summary>
/// An anonymous request to a path under <c>/api/v1</c> that has no operation is refused <c>401</c> with no body,
/// before routing — so the refusal says nothing about which paths exist (plan 025 D33, plan 026 Q1). The signed-in
/// case, the container's <c>404</c> <c>Problem</c>, is <c>Ops/UnknownPathTests</c>'.
/// </summary>
[TestFixture]
[Category("BothBackends")]
public sealed class AnonymousRequestTests : BothBackendsTest
{
    [TestCase("/api/v1/q1-no-such-operation")]
    [TestCase("/api/v1/q1-no-such-operation/with/depth")]
    public async Task Should_RefuseWithABodiless401_When_AnAnonymousCallerAsksForAPathWithNoOperation(string path)
    {
        var response = await Api.UnmappedPaths(string.Empty).GetRawAsync(path, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), $"GET {path}: {response.Content}");
        Assert.That(response.Content, Is.Empty, "an anonymous refusal carries nothing a caller could map the API with");
    }
}

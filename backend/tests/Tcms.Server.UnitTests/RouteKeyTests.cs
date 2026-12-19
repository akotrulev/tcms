using Microsoft.AspNetCore.Routing.Patterns;

namespace Tcms.Server.UnitTests;

[TestFixture]
public sealed class RouteKeyTests
{
    [TestCase("get", "/projects/{projectId}/cases/{caseId}", "GET /projects/{}/cases/{}")]
    [TestCase("GET", "/projects/{id:guid}/cases/{key}", "GET /projects/{}/cases/{}")]
    [TestCase("post", "/files/{name}.{ext}", "POST /files/{}.{}")]
    public void Should_IgnoreParameterNamesAndConstraints_When_Keyed(string method, string path, string expected)
    {
        Assert.That(RouteKey.Of(method, path), Is.EqualTo(expected));
    }

    [Test]
    public void Should_KeyAPatternLikeItsText_When_ThePatternWasParsedElsewhere()
    {
        Assert.That(
            RouteKey.Of("GET", RoutePatternFactory.Parse("/a/{b}")),
            Is.EqualTo(RouteKey.Of("GET", "/a/{c}")));
    }
}

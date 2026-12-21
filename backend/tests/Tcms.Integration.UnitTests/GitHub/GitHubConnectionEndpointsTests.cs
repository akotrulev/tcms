using Microsoft.AspNetCore.Http;
using Tcms.Http.Contract;
using Tcms.Integration.GitHub;

namespace Tcms.Integration.UnitTests.GitHub;

/// <summary>The status each answer of a connect or a disconnect has (<c>connectGithub</c>, <c>disconnectGithub</c>).</summary>
[TestFixture]
public sealed class GitHubConnectionEndpointsTests
{
    private static readonly Guid Project = new("db000000-0000-4000-8000-000000000001");

    private static GithubConnectionSecret Secret() => new(
        new GithubConnection(DateTimeOffset.UnixEpoch, null, "http://localhost/hook", null, null, Project), "secret");

    [TestCase(true, StatusCodes.Status201Created)]
    [TestCase(false, StatusCodes.Status200OK)]
    public void Should_Answer201ThenOk_When_ASecretIsShown(bool created, int status)
    {
        var result = GitHubConnectionEndpoints.Render(new GitHubConnectionWrite.Shown(Secret(), created), Project);

        Assert.That(((IStatusCodeHttpResult)result).StatusCode, Is.EqualTo(status));
    }

    [Test]
    public void Should_Answer204_When_ARepositoryIsDisconnected()
    {
        Assert.That(
            ((IStatusCodeHttpResult)GitHubConnectionEndpoints.Render(new GitHubConnectionWrite.Disconnected(), Project)).StatusCode,
            Is.EqualTo(StatusCodes.Status204NoContent));
    }

    [Test]
    public void Should_Answer404_When_TheProjectOrRepositoryCannotBeReached()
    {
        Assert.That(
            ((IStatusCodeHttpResult)GitHubConnectionEndpoints.Render(new GitHubConnectionWrite.NotFound(), Project)).StatusCode,
            Is.EqualTo(StatusCodes.Status404NotFound));
    }

    [Test]
    public void Should_Answer403_When_TheCallerLacksProjectSettings()
    {
        Assert.That(
            ((IStatusCodeHttpResult)GitHubConnectionEndpoints.Render(new GitHubConnectionWrite.Forbidden(), Project)).StatusCode,
            Is.EqualTo(StatusCodes.Status403Forbidden));
    }
}

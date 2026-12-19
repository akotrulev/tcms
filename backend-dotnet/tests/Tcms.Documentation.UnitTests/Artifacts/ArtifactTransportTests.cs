using Microsoft.AspNetCore.Http;
using Tcms.Documentation.Artifacts;
using Tcms.Http;

namespace Tcms.Documentation.UnitTests.Artifacts;

/// <summary>What a create answers when it did not create, for both registers.</summary>
[TestFixture]
public sealed class ArtifactTransportTests
{
    [Test]
    public void Should_Answer409_When_TheReplacedRowChangedUnderTheCreate() =>
        Assert.That(Status(new ArtifactWrite.Stale()), Is.EqualTo(409));

    [Test]
    public void Should_AnswerABodiless403_When_TheKeyIsNotHeld() =>
        Assert.That(Status(new ArtifactWrite.Forbidden()), Is.EqualTo(403));

    [Test]
    public void Should_NameTheScope_When_TheKeyIsNotHeldThere()
    {
        var answer = (ProblemResult)ArtifactEndpoints.Registered(ArtifactRows.Project, new ArtifactWrite.ForbiddenAtScope(), "x");

        Assert.Multiple(() =>
        {
            Assert.That((answer.Problem.Status, answer.Problem.Title), Is.EqualTo((403, "Not allowed at this scope")));
            Assert.That(answer.Problem.Errors!["scope"].Single(), Does.Contain("Test Lead"));
        });
    }

    [Test]
    public void Should_Throw_When_AnotherWritesOutcomeReachesACreate() =>
        Assert.That(
            () => ArtifactEndpoints.Registered(ArtifactRows.Project, new ArtifactWrite.Deleted(), "x"), Throws.InvalidOperationException);

    [TestCase(null, null)]
    [TestCase("   ", null)]
    [TestCase(" intent-1 ", "intent-1")]
    public void Should_ReserveTheTrimmedKey_When_OneIsSent(string? header, string? key)
    {
        var http = new DefaultHttpContext();
        if (header is not null)
        {
            http.Request.Headers["Idempotency-Key"] = header;
        }

        Assert.That(ArtifactEndpoints.KeyOf(http.Request), Is.EqualTo(key));
    }

    private static int? Status(ArtifactWrite outcome) =>
        ((IStatusCodeHttpResult)ArtifactEndpoints.Registered(ArtifactRows.Project, outcome, "x")).StatusCode;
}

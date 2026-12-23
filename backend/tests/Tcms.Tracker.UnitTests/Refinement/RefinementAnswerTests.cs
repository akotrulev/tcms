using Microsoft.AspNetCore.Http;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Tracker.Refinement;

namespace Tcms.Tracker.UnitTests.Refinement;

/// <summary>The status and problem type each reply of the refinement is answered with.</summary>
[TestFixture]
public sealed class RefinementAnswerTests
{
    private static readonly TestCaseData[] Problems =
    [
        Problem(new RefinementReply.PersonRequired(), 403, "person-required"),
        Problem(new RefinementReply.Superseded(), 409, "proposal-superseded"),
        Problem(new RefinementReply.AlreadyDecided(), 409, "already-decided"),
        Problem(new RefinementReply.Stale(), 409, "about:blank"),
        Problem(new RefinementReply.Blocked(RefinementBlocker.NOT_REFINABLE, "why"), 422, "not-refinable"),
        Problem(new RefinementReply.Blocked(RefinementBlocker.DONE, "why"), 422, "issue-done"),
        Problem(new RefinementReply.Blocked(RefinementBlocker.RELEASE_FROZEN, "why"), 422, "release-frozen"),
    ];

    [TestCaseSource(nameof(Problems))]
    public void Should_AnswerTheProblemOfTheRefusal(object reply, int status, string type)
    {
        var answer = (ProblemResult)RefinementEndpoints.Answer((RefinementReply)reply);

        Assert.That((answer.Problem.Status, answer.Problem.Type), Is.EqualTo((status, type)));
    }

    [Test]
    public void Should_Answer403_When_ThePermissionIsMissing()
    {
        var answer = (ProblemResult)RefinementEndpoints.Answer(new RefinementReply.Forbidden());

        Assert.That(answer.Problem.Status, Is.EqualTo(403));
    }

    [Test]
    public void Should_NameTheFields_When_TheRequestIsInvalid()
    {
        var answer = (ProblemResult)RefinementEndpoints.Answer(
            new RefinementReply.Invalid(FieldErrors.One("itemIds", "none")));

        Assert.That(answer.Problem.Errors?.Keys, Is.EqualTo(new[] { "itemIds" }));
    }

    [Test]
    public void Should_Answer404_When_TheIssueCannotBeSeen() =>
        Assert.That(
            (RefinementEndpoints.Answer(new RefinementReply.NotFound()) as IStatusCodeHttpResult)?.StatusCode, Is.EqualTo(404));

    [Test]
    public void Should_Answer200WithTheOutcome_When_AFilingWasTaken()
    {
        var outcome = new RefinementOutcome([], null, null);

        var answer = RefinementEndpoints.Answer(new RefinementReply.Filed(outcome));

        Assert.That((answer as IValueHttpResult)?.Value, Is.SameAs(outcome));
    }

    [Test]
    public void Should_Answer200WithTheResult_When_ItemsWereAccepted()
    {
        var result = new RefinementAcceptResult([], 0, new Tcms.Http.Contract.Refinement(0, null, null, true, [], 0, []));

        var answer = RefinementEndpoints.Answer(new RefinementReply.Accepted(result));

        Assert.That((answer as IValueHttpResult)?.Value, Is.SameAs(result));
    }

    [TestCase("""{"items":"all of them"}""")]
    [TestCase("""[1]""")]
    public async Task Should_NameTheBody_When_AnAcceptCannotBeReadAsOne(string body)
    {
        var sent = System.Text.Json.JsonDocument.Parse(body).RootElement;

        var answer = await RefinementEndpoints.AcceptAsync("PAY-2", sent, null!, null!, CancellationToken.None);

        Assert.That(((ProblemResult)answer).Problem.Errors?.Keys, Is.EqualTo(new[] { "body" }));
    }

    [Test]
    public void Should_Answer200WithTheRefinement_When_ItWasRead()
    {
        var refinement = new Tcms.Http.Contract.Refinement(0, null, null, true, [], 0, []);

        var answer = RefinementEndpoints.Answer(new RefinementReply.Read(refinement));

        Assert.That((answer as IValueHttpResult)?.Value, Is.SameAs(refinement));
    }

    [Test]
    public void Should_Answer200WithTheMaterial_When_ItWasRead()
    {
        var material = new RefinementMaterial(
            [], [], [], [], [], null, "PAY-2", IssueLevel.STORY, [], null, [], [], "Title", "Story", []);

        var answer = RefinementEndpoints.Answer(new RefinementReply.Material(material));

        Assert.That((answer as IValueHttpResult)?.Value, Is.SameAs(material));
    }

    private static TestCaseData Problem(object reply, int status, string type) =>
        new TestCaseData(reply, status, type).SetArgDisplayNames(type);
}

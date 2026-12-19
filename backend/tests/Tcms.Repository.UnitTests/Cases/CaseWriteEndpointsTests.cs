using Microsoft.AspNetCore.Http;
using Tcms.Http;
using Tcms.Repository.Cases;

namespace Tcms.Repository.UnitTests.Cases;

/// <summary>The one mapping of a refused case write to its answer, so a create and an edit cannot answer one refusal two ways.</summary>
[TestFixture]
public sealed class CaseWriteEndpointsTests
{
    private static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> Errors =
        new Dictionary<string, IReadOnlyList<string>> { ["title"] = ["Enter a title."] };

    private static ProblemResult ProblemOf(CaseWrite outcome) => (ProblemResult)CaseEndpoints.Refusal(outcome, "edit test cases in this project");

    [Test]
    public void Should_AnswerABodilessNotFound_When_TheCaseIsUnreachable() =>
        Assert.That(CaseEndpoints.Refusal(new CaseWrite.NotFound(), "x"), Is.InstanceOf<Microsoft.AspNetCore.Http.HttpResults.NotFound>());

    [Test]
    public void Should_NameTheActionAndNoPermissionKey_When_TheCallerIsForbidden() =>
        Assert.That(ProblemOf(new CaseWrite.Forbidden()).Problem.Detail, Is.EqualTo("You do not have permission to edit test cases in this project."));

    [Test]
    public void Should_SayWhoMayDelete_When_TheCallerIsNotTheAuthor() =>
        Assert.That(
            ProblemOf(new CaseWrite.NotTheAuthor()).Problem.Detail,
            Is.EqualTo("You can only delete test cases you created. Ask a test lead to delete this one."));

    [Test]
    public void Should_Answer400WithTheFieldErrors_When_TheEditIsInvalid()
    {
        var problem = ProblemOf(new CaseWrite.Invalid(Errors));

        Assert.That(new object?[] { problem.Problem.Status, problem.Problem.Title }, Is.EqualTo(new object?[] { 400, "Validation failed" }));
    }

    [Test]
    public void Should_TellTheCallerToReloadTheCase_When_TheWriteIsStale() =>
        Assert.That(ProblemOf(new CaseWrite.Stale()).Problem.Detail, Is.EqualTo("Reload the case to see the newer version, then reapply your change."));

    [Test]
    public void Should_Answer409WithTheLaddersSentence_When_TheMoveIsRefused()
    {
        var problem = ProblemOf(new CaseWrite.Refused("Submit it for review first."));

        Assert.That(new object?[] { problem.Problem.Status, problem.Problem.Title, problem.Problem.Detail }, Is.EqualTo(new object?[] { 409, "Status change refused", "Submit it for review first." }));
    }

    [Test]
    public void Should_RefuseToMapASuccess_When_ACallSiteRoutesWrongly() =>
        Assert.Throws<InvalidOperationException>(() => CaseEndpoints.Refusal(new CaseWrite.Deleted(), "x"));
}

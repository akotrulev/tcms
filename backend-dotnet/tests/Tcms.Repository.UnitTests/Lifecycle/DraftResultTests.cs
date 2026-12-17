using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Tcms.Http;
using Tcms.Repository.Cases;
using Tcms.Repository.Lifecycle;

namespace Tcms.Repository.UnitTests.Lifecycle;

/// <summary>The one mapping of a draft outcome to its answer.</summary>
[TestFixture]
public sealed class DraftResultTests
{
    [Test]
    public void Should_Answer200WithTheDraft_When_OneIsFound()
    {
        var view = new CaseDraftView(3, false, DateTimeOffset.UnixEpoch, null);

        Assert.That(((Ok<CaseDraftView>)CaseEndpoints.DraftResult(new DraftWrite.Found(view))).Value, Is.SameAs(view));
    }

    [Test]
    public void Should_Answer204_When_ThereIsNoDraft() =>
        Assert.That(CaseEndpoints.DraftResult(new DraftWrite.Empty()), Is.InstanceOf<NoContent>());

    [Test]
    public void Should_Answer204_When_TheDraftIsDiscarded() =>
        Assert.That(CaseEndpoints.DraftResult(new DraftWrite.Discarded()), Is.InstanceOf<NoContent>());

    [Test]
    public void Should_Answer400OnTheNamedField_When_TheDraftIsInvalid()
    {
        var problem = (ProblemResult)CaseEndpoints.DraftResult(new DraftWrite.Invalid("content", "Too large."));

        Assert.That(problem.Problem.Status, Is.EqualTo(400));
    }

    [Test]
    public void Should_NameTheActionAndNoPermissionKey_When_Forbidden() =>
        Assert.That(
            ((ProblemResult)CaseEndpoints.DraftResult(new DraftWrite.Forbidden())).Problem.Detail,
            Is.EqualTo("You do not have permission to edit test cases in this project."));

    [Test]
    public void Should_AnswerABodilessNotFound_When_TheCaseIsUnreachable() =>
        Assert.That(CaseEndpoints.DraftResult(new DraftWrite.NotFound()), Is.InstanceOf<NotFound>());
}

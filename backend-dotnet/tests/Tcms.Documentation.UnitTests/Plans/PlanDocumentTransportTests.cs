using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Documentation.Links;
using Tcms.Documentation.Plans;
using Tcms.Http;

namespace Tcms.Documentation.UnitTests.Plans;

/// <summary>The status and body each refusal of a plan's document answers with.</summary>
[TestFixture]
public sealed class PlanDocumentTransportTests
{
    private static readonly Guid Other = new("00000000-0000-0000-0000-000000000009");

    [Test]
    public void Should_NameThePage_When_ThePlanAlreadyHasADocument()
    {
        var answer = (JsonHttpResult<PlanHasDocumentProblem>)PlanDocumentEndpoints.Refusal(
            new PlanDocumentWrite.AlreadyExists(Other, "DOC-1"));

        Assert.Multiple(() =>
        {
            Assert.That((answer.StatusCode, answer.ContentType), Is.EqualTo((409, "application/problem+json")));
            Assert.That(answer.Value!.PageId, Is.EqualTo(Other));
            Assert.That(answer.Value.Detail, Does.Contain("DOC-1"));
        });
    }

    [TestCase("TP-1", "That page is already TP-1's document.")]
    [TestCase(null, "That page is already the document of another plan.")]
    public void Should_NameThePlan_When_ThePageIsTaken(string? key, string opening)
    {
        var answer = (JsonHttpResult<PageTakenProblem>)PlanDocumentEndpoints.Refusal(
            new PlanDocumentWrite.TakenByAnotherPlan(Other, key));

        Assert.Multiple(() =>
        {
            Assert.That((answer.StatusCode, answer.Value!.PlanId), Is.EqualTo((409, Other)));
            Assert.That(answer.Value!.Detail, Does.StartWith(opening));
        });
    }

    [Test]
    public void Should_NameTheMissingPage_When_TheBodyHasNone()
    {
        var answer = (ProblemResult)PlanDocumentEndpoints.Refusal(new PlanDocumentWrite.Invalid());

        Assert.That((answer.Problem.Status, answer.Problem.Errors!.Keys.Single()), Is.EqualTo((400, "pageId")));
    }

    [Test]
    public void Should_Answer403_When_TheCallerMayNotWriteDocumentation() =>
        Assert.That(((ProblemResult)PlanDocumentEndpoints.Refusal(new PlanDocumentWrite.Forbidden())).Problem.Status, Is.EqualTo(403));

    [Test]
    public void Should_Answer409_When_ThePageChangedUnderTheWrite() =>
        Assert.That(((ProblemResult)PlanDocumentEndpoints.Refusal(new PlanDocumentWrite.Stale())).Problem.Status, Is.EqualTo(409));

    [Test]
    public void Should_AnswerABodilessNotFound_When_ThereIsNothingToReach() =>
        Assert.That(
            ((IStatusCodeHttpResult)PlanDocumentEndpoints.Refusal(new PlanDocumentWrite.NotFound())).StatusCode, Is.EqualTo(404));

    [Test]
    public void Should_Throw_When_ASuccessIsRoutedToTheRefusals() =>
        Assert.That(() => PlanDocumentEndpoints.Refusal(new PlanDocumentWrite.Unlinked()), Throws.InvalidOperationException);

    [Test]
    public async Task Should_AskForAPageFirst_When_ThePutNamesNone()
    {
        await using var provider = DocumentationServices.Build();
        await using var scope = provider.CreateAsyncScope();
        var documents = scope.ServiceProvider.GetRequiredService<PlanDocumentService>();

        // Before the gate, as the Java's controller: nothing is read, so the connection string nothing opens is enough.
        var outcome = await documents.LinkAsync(Other, Other, Other, null, CancellationToken.None);

        Assert.That(outcome, Is.InstanceOf<PlanDocumentWrite.Invalid>().And.Property(nameof(LinkOutcome.Wrote)).False);
    }
}

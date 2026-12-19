using Microsoft.AspNetCore.Http;
using Tcms.Documentation.Links;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Documentation.UnitTests.Links;

/// <summary>The status each refusal of a link write answers with, and which outcomes wrote a row.</summary>
[TestFixture]
public sealed class LinkTransportTests
{
    private static readonly Dictionary<string, IReadOnlyList<string>> NoErrors = [];

    private static IEnumerable<TestCaseData> Refusals()
    {
        yield return Case(new LinkWrite<BlockLink>.Forbidden(), 403, "Not allowed");
        yield return Case(new LinkWrite<BlockLink>.Invalid(NoErrors), 400, "Validation failed");
        yield return Case(new LinkWrite<BlockLink>.Stale(), 409, "Someone else saved first");

        static TestCaseData Case(object outcome, int status, string title) =>
            new TestCaseData(outcome, status, title).SetArgDisplayNames(title);
    }

    [TestCaseSource(nameof(Refusals))]
    public void Should_AnswerItsOwnStatus_When_ALinkWriteIsRefused(object outcome, int status, string title)
    {
        var answer = (ProblemResult)LinkResults.Refusal((LinkWrite<BlockLink>)outcome, "link test cases");

        Assert.That((answer.Problem.Status, answer.Problem.Title), Is.EqualTo((status, title)));
    }

    [Test]
    public void Should_NameTheActionAndNoKey_When_ALinkWriteIsForbidden()
    {
        var answer = (ProblemResult)LinkResults.Refusal(new LinkWrite<BlockLink>.Forbidden(), "link test cases");

        Assert.That(
            (answer.Problem.Detail, answer.Problem.Permission), Is.EqualTo(("You do not have permission to link test cases.", (string?)null)));
    }

    [Test]
    public void Should_AnswerABodilessNotFound_When_TheTargetIsUnreachable() =>
        Assert.That(
            ((IStatusCodeHttpResult)LinkResults.Refusal(new LinkWrite<BlockLink>.NotFound(), "link")).StatusCode, Is.EqualTo(404));

    [Test]
    public void Should_Throw_When_ASuccessIsRoutedToTheRefusals() =>
        Assert.That(() => LinkResults.Refusal(new LinkWrite<BlockLink>.Deleted(), "link"), Throws.InvalidOperationException);

    [Test]
    public void Should_CountAsWritten_When_ARowWasCreatedRemovedOrChanged()
    {
        Assert.Multiple(() =>
        {
            Assert.That(new LinkWrite<int>.Created(1).Wrote, Is.True);
            Assert.That(new LinkWrite<int>.Deleted().Wrote, Is.True);
            Assert.That(new LinkWrite<int>.Relabelled(1, true).Wrote, Is.True);
            Assert.That(new LinkWrite<int>.Relabelled(1, false).Wrote, Is.False);
            Assert.That(new LinkWrite<int>.Existing(1).Wrote, Is.False);
            Assert.That(new LinkWrite<int>.Duplicate().Wrote, Is.False);
            Assert.That(new LinkWrite<int>.Duplicate().Name, Is.EqualTo("duplicate"));
        });
    }
}

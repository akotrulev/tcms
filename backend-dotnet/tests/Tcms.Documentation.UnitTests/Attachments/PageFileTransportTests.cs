using Microsoft.AspNetCore.Http;
using Tcms.Documentation.Attachments;
using Tcms.Http;

namespace Tcms.Documentation.UnitTests.Attachments;

/// <summary>The status and sentence each refusal of a page's file answers with.</summary>
[TestFixture]
public sealed class PageFileTransportTests
{
    [TestCase(1, "An image block on this page shows this file. Remove or repoint that block first.")]
    [TestCase(3, "3 image blocks on this page show this file. Remove or repoint them first.")]
    public void Should_CountTheBlocks_When_TheFileIsInUse(long blocks, string detail)
    {
        var answer = (ProblemResult)DocPageAttachmentEndpoints.Refusal(new PageFileWrite.InUse(blocks));

        Assert.That(
            (answer.Problem.Status, answer.Problem.Title, answer.Problem.Detail), Is.EqualTo((409, "File is in use", detail)));
    }

    [Test]
    public void Should_Answer403_When_TheCallerMayNotEditDocumentation() =>
        Assert.That(((ProblemResult)DocPageAttachmentEndpoints.Refusal(new PageFileWrite.Forbidden())).Problem.Status, Is.EqualTo(403));

    [Test]
    public void Should_AnswerABodilessNotFound_When_ThereIsNothingToReach() =>
        Assert.That(
            ((IStatusCodeHttpResult)DocPageAttachmentEndpoints.Refusal(new PageFileWrite.NotFound())).StatusCode, Is.EqualTo(404));

    [Test]
    public void Should_Throw_When_ASuccessIsRoutedToTheRefusals() =>
        Assert.That(() => DocPageAttachmentEndpoints.Refusal(new PageFileWrite.Deleted()), Throws.InvalidOperationException);
}

using Microsoft.AspNetCore.Http;
using Tcms.Documentation.Pages;
using Tcms.Http;

namespace Tcms.Documentation.UnitTests.Pages;

/// <summary>The <c>If-Match</c> header and the status each refusal of a page write answers with.</summary>
[TestFixture]
public sealed class DocPageTransportTests
{
    private static IEnumerable<TestCaseData> Refusals()
    {
        yield return Case(new DocPageWrite.Forbidden(), 403, "Not allowed");
        yield return Case(new DocPageWrite.Stale(), 409, "Someone else saved first");
        yield return Case(new DocPageWrite.Invalid(new Dictionary<string, IReadOnlyList<string>>()), 400, "Validation failed");
        yield return Case(new DocPageWrite.WouldBreak(2, 0), 409, "Page is not empty");
        yield return Case(new DocPageWrite.WouldBreak(0, 1), 409, "Something still links here");

        static TestCaseData Case(object outcome, int status, string title) =>
            new TestCaseData(outcome, status, title).SetArgDisplayNames(title);
    }

    [TestCase(null, null)]
    [TestCase("  ", null)]
    [TestCase("7", 7L)]
    [TestCase("\"7\"", 7L)]
    public void Should_ReadTheVersion_When_TheHeaderIsOne(string? header, long? version) =>
        Assert.That((IfMatch.TryParse(header, out var read), read), Is.EqualTo((true, version)));

    [TestCase("not-a-number")]
    [TestCase("W/\"7\"")]
    [TestCase("\"")]
    public void Should_Refuse_When_TheHeaderIsNotAVersion(string header) =>
        Assert.That(IfMatch.TryParse(header, out _), Is.False);

    [TestCaseSource(nameof(Refusals))]
    public void Should_AnswerItsOwnStatus_When_AWriteIsRefused(object outcome, int status, string title)
    {
        var answer = (ProblemResult)DocPageEndpoints.Refusal((DocPageWrite)outcome, "edit documentation pages in this project");

        Assert.That((answer.Problem.Status, answer.Problem.Title), Is.EqualTo((status, title)));
    }

    [Test]
    public void Should_AnswerABodilessNotFound_When_ThePageIsUnreachable() =>
        Assert.That(
            ((IStatusCodeHttpResult)DocPageEndpoints.Refusal(new DocPageWrite.NotFound(), "delete")).StatusCode,
            Is.EqualTo(404));

    [TestCase(1, "1 child page.")]
    [TestCase(2, "2 child pages.")]
    public void Should_CountTheChildren_When_APageIsNotEmpty(int children, string counted)
    {
        var answer = (ProblemResult)DocPageEndpoints.Refusal(new DocPageWrite.WouldBreak(children, 0), "delete");

        Assert.That(answer.Problem.Detail, Does.Contain(counted));
    }

    [Test]
    public void Should_Throw_When_ASuccessIsRoutedToTheRefusals() =>
        Assert.That(() => DocPageEndpoints.Refusal(new DocPageWrite.Deleted(), "delete"), Throws.InvalidOperationException);
}

namespace Tcms.Http.UnitTests;

[TestFixture]
public sealed class ContainerProblemsTests
{
    [TestCase(400, "The request could not be read")]
    [TestCase(404, "No such endpoint")]
    [TestCase(405, "Method not allowed")]
    [TestCase(406, "Not acceptable")]
    [TestCase(415, "Unsupported content type")]
    [TestCase(500, "Something went wrong")]
    public void Should_AnswerTheCuratedTitle_When_TheStatusIsKnown(int status, string title)
    {
        var problem = ContainerProblems.For(status).Problem;

        Assert.Multiple(() =>
        {
            Assert.That(problem.Title, Is.EqualTo(title));
            Assert.That(problem.Status, Is.EqualTo(status));
            Assert.That(problem.Type, Is.EqualTo("about:blank"));
        });
    }

    [Test]
    public void Should_AnswerTheReasonPhrase_When_TheStatusIsNotInTheTable()
    {
        var problem = ContainerProblems.For(413).Problem;

        Assert.Multiple(() =>
        {
            Assert.That(problem.Title, Is.EqualTo("Payload Too Large"));
            Assert.That(problem.Detail, Is.EqualTo("The request was refused."));
        });
    }

    [Test]
    public void Should_AnswerRequestFailed_When_TheStatusHasNoReasonPhrase()
    {
        Assert.That(ContainerProblems.For(599).Problem.Title, Is.EqualTo("Request failed"));
    }
}

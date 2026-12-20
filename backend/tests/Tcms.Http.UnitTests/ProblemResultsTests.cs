using Tcms.Http.Contract;

namespace Tcms.Http.UnitTests;

[TestFixture]
public sealed class ProblemResultsTests
{
    private static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> TitleErrors =
        new Dictionary<string, IReadOnlyList<string>> { ["title"] = ["Give the case a title."] };

    [Test]
    public void Should_OmitEveryOptionalMember_When_TheyAreNull()
    {
        var body = ProblemJson.Serialize(ProblemResults.Conflict("Folder is not empty", "Move its cases first.").Problem);

        Assert.That(ProblemJson.MemberNames(body), Is.EqualTo(new[] { "type", "title", "status", "detail" }));
    }

    [Test]
    public void Should_WriteEveryMember_When_TheOptionalMembersAreSet()
    {
        var problem = new Problem("detail", TitleErrors, 4, "case:approve", ProblemScope.PROJECT, 400, "title", "gherkin-syntax");

        var body = ProblemJson.Serialize(problem);

        Assert.That(
            ProblemJson.MemberNames(body),
            Is.EquivalentTo(new[] { "type", "title", "status", "detail", "permission", "scope", "line", "errors" }));
    }

    [Test]
    public void Should_CarryTitleAndDetailWithNoErrors_When_ABadRequestNamesNoField()
    {
        var body = ProblemJson.Serialize(ProblemResults.BadRequest("Name something to search for", "Search by text with q.").Problem);

        Assert.Multiple(() =>
        {
            Assert.That(body.GetProperty("status").GetInt32(), Is.EqualTo(400));
            Assert.That(body.GetProperty("title").GetString(), Is.EqualTo("Name something to search for"));
            Assert.That(ProblemJson.MemberNames(body), Is.EqualTo(new[] { "type", "title", "status", "detail" }));
        });
    }

    [Test]
    public void Should_NamePermissionAndScope_When_ForbiddenForAMissingKey()
    {
        var body = ProblemJson.Serialize(
            ProblemResults.Forbidden("You cannot approve cases here.", "case:approve", ProblemScope.PROJECT).Problem);

        Assert.Multiple(() =>
        {
            Assert.That(body.GetProperty("status").GetInt32(), Is.EqualTo(403));
            Assert.That(body.GetProperty("permission").GetString(), Is.EqualTo("case:approve"));
            Assert.That(body.GetProperty("scope").GetString(), Is.EqualTo("PROJECT"));
            Assert.That(body.TryGetProperty("errors", out _), Is.False);
        });
    }

    [Test]
    public void Should_OmitPermission_When_ForbiddenForAReasonThatIsNotAKey()
    {
        var body = ProblemJson.Serialize(ProblemResults.Forbidden("Only the author may withdraw it.").Problem);

        Assert.That(body.TryGetProperty("permission", out _), Is.False);
    }

    [Test]
    public void Should_Answer413WithTheTitleAndDetail_When_PayloadTooLarge()
    {
        var problem = ProblemResults.PayloadTooLarge("File too large", "Attach a smaller file.").Problem;

        Assert.That(new object?[] { problem.Status, problem.Title, problem.Detail }, Is.EqualTo(new object?[] { 413, "File too large", "Attach a smaller file." }));
    }

    [Test]
    public void Should_CarryTheFieldErrors_When_BadRequest()
    {
        var body = ProblemJson.Serialize(ProblemResults.BadRequest(TitleErrors).Problem);

        Assert.Multiple(() =>
        {
            Assert.That(body.GetProperty("status").GetInt32(), Is.EqualTo(400));
            Assert.That(body.GetProperty("detail").GetString(), Is.EqualTo("Check the highlighted fields."));
            Assert.That(body.GetProperty("errors").GetProperty("title")[0].GetString(), Is.EqualTo("Give the case a title."));
        });
    }

    [Test]
    public void Should_TellTheReaderWhatToReload_When_Stale()
    {
        var problem = ProblemResults.Stale("suite").Problem;

        Assert.Multiple(() =>
        {
            Assert.That(problem.Status, Is.EqualTo(409));
            Assert.That(problem.Detail, Does.StartWith("Reload the suite "));
        });
    }

    [TestCase(429)]
    [TestCase(422)]
    public void Should_AnswerTheStatus_When_TheFactoryNamesIt(int status)
    {
        var result = status == 429
            ? ProblemResults.TooManyRequests("Wait 3 seconds, then retry.")
            : ProblemResults.Unprocessable("Password too short", "Use at least 12 characters.");

        Assert.That(result.Problem.Status, Is.EqualTo(status));
    }

    [Test]
    public void Should_TypeTheStubAnswerNotImplemented_When_AnOperationIsNotPorted()
    {
        var problem = ProblemResults.NotImplemented("GET /projects/{projectId}").Problem;

        Assert.Multiple(() =>
        {
            Assert.That(problem.Type, Is.EqualTo("not-implemented"));
            Assert.That(problem.Title, Is.EqualTo("Not implemented"));
            Assert.That(problem.Status, Is.EqualTo(501));
            Assert.That(problem.Detail, Does.StartWith("GET /projects/{projectId} is in the API contract"));
        });
    }

    [Test]
    public void Should_NameTheTraceId_When_AnInternalError()
    {
        var problem = ProblemResults.InternalError("4bf92f3577b34da6a3ce929d0e0e4736").Problem;

        Assert.Multiple(() =>
        {
            Assert.That(problem.Status, Is.EqualTo(500));
            Assert.That(problem.Type, Is.EqualTo(ProblemResults.BlankType));
            Assert.That(problem.Detail, Does.Contain("trace id 4bf92f3577b34da6a3ce929d0e0e4736"));
        });
    }

    [Test]
    public async Task Should_WriteStatusMediaTypeAndBody_When_Executed()
    {
        var (response, body) = await ProblemJson.ExecuteAsync(ProblemResults.Stale("case"));

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(409));
            Assert.That(response.ContentType, Is.EqualTo("application/problem+json"));
            Assert.That(body.GetProperty("title").GetString(), Is.EqualTo("Someone else saved first"));
        });
    }
}

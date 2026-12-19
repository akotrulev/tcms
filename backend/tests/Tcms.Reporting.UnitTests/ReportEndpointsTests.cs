using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Http.Contract;
using JobStatus = Tcms.Http.Contract.ReportJobStatus;

namespace Tcms.Reporting.UnitTests;

/// <summary>What each outcome of the report pipeline is answered with.</summary>
[TestFixture]
public sealed class ReportEndpointsTests
{
    private static readonly Guid Project = new("00000000-0000-7000-8000-000000000002");

    private static readonly ReportJob Job = new(
        null, null, "MD", new Guid("00000000-0000-7000-8000-000000000001"), null, DateTimeOffset.UnixEpoch, null, JobStatus.PENDING,
        "run_summary");

    private static readonly string Poll = $"/api/v1/projects/{Project:D}/reports/jobs/{Job.JobId:D}";

    [Test]
    public async Task Should_Answer202AtThePoll_When_TheJobIsQueued()
    {
        var response = await AnsweredAsync(new ReportJobRequest.Accepted(Job));

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(StatusCodes.Status202Accepted));
            Assert.That(response.Headers.Location.ToString(), Is.EqualTo(Poll));
        });
    }

    [Test]
    public async Task Should_Answer200AtTheSamePoll_When_TheKeyIsReplayed()
    {
        var response = await AnsweredAsync(new ReportJobRequest.Replayed(Job));

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(StatusCodes.Status200OK));
            Assert.That(response.Headers.Location.ToString(), Is.EqualTo(Poll));
        });
    }

    [Test]
    public async Task Should_Answer400_When_TheRequestIsRefused()
    {
        var errors = new Dictionary<string, IReadOnlyList<string>> { ["format"] = ["no"] };

        var response = await AnsweredAsync(new ReportJobRequest.Invalid(errors));

        Assert.That(response.StatusCode, Is.EqualTo(StatusCodes.Status400BadRequest));
    }

    [Test]
    public async Task Should_Answer403_When_TheCallerMayNotExport()
    {
        var response = await AnsweredAsync(new ReportJobRequest.Forbidden());

        Assert.That(response.StatusCode, Is.EqualTo(StatusCodes.Status403Forbidden));
    }

    [Test]
    public async Task Should_Answer404_When_TheProjectIsUnreachable()
    {
        var response = await AnsweredAsync(new ReportJobRequest.NotFound());

        Assert.That(response.StatusCode, Is.EqualTo(StatusCodes.Status404NotFound));
    }

    [TestCaseSource(nameof(Reads))]
    public async Task Should_AnswerTheReadsStatus_When_AReadComesBack(ReportRead<string> read, int status)
    {
        var response = await ExecutedAsync(
            ReportEndpoints.Answer(read, _ => Results.Ok(), Results.StatusCode(StatusCodes.Status403Forbidden)));

        Assert.That(response.StatusCode, Is.EqualTo(status));
    }

    private static IEnumerable<TestCaseData> Reads()
    {
        yield return new TestCaseData(new ReportRead<string>.Found("x"), StatusCodes.Status200OK);
        yield return new TestCaseData(new ReportRead<string>.Forbidden(), StatusCodes.Status403Forbidden);
        yield return new TestCaseData(new ReportRead<string>.NotFound(), StatusCodes.Status404NotFound);
    }

    private static async Task<HttpResponse> AnsweredAsync(ReportJobRequest outcome)
    {
        var http = Context();
        await ReportEndpoints.Answer(outcome, Project, http.Response).ExecuteAsync(http);
        return http.Response;
    }

    private static async Task<HttpResponse> ExecutedAsync(IResult result)
    {
        var http = Context();
        await result.ExecuteAsync(http);
        return http.Response;
    }

    private static DefaultHttpContext Context()
    {
        var http = new DefaultHttpContext
        {
            RequestServices = new ServiceCollection().AddLogging().BuildServiceProvider(),
        };
        http.Response.Body = new MemoryStream();
        return http;
    }
}

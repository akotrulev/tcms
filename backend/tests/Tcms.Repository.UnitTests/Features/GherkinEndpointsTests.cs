using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Repository.Cases;
using Tcms.Repository.Features;

namespace Tcms.Repository.UnitTests.Features;

/// <summary>The transport decisions of the Gherkin endpoints that happen BEFORE the service is asked: what media type is read, how much of it, and how a result is spelled on the wire.</summary>
[TestFixture]
public sealed class GherkinEndpointsTests
{
    private static readonly Guid Project = Guid.Parse("0193f000-0000-7000-8000-00000000f731");

    private static DefaultHttpContext Paste(string contentType, byte[] body, long? declared = null)
    {
        var http = new DefaultHttpContext();
        http.Request.ContentType = contentType;
        http.Request.Body = new MemoryStream(body);
        http.Request.ContentLength = declared ?? body.Length;
        return http;
    }

    private static async Task<int> StatusOfAsync(IResult result)
    {
        var http = new DefaultHttpContext { Response = { Body = new MemoryStream() } };
        await result.ExecuteAsync(http);
        return http.Response.StatusCode;
    }

    [TestCase("application/json")]
    [TestCase(null)]
    [TestCase("not a media type")]
    public async Task Should_Answer415_When_TheBodyIsNotPlainText(string? contentType)
    {
        var http = Paste(contentType!, "{}"u8.ToArray());

        var result = await CaseEndpoints.ParseGherkinAsync(Project, http, null!, CancellationToken.None);

        Assert.That(await StatusOfAsync(result), Is.EqualTo(415));
    }

    [Test]
    public async Task Should_Answer413WithoutReadingTheBody_When_TheDeclaredLengthIsOverTheCap()
    {
        var http = Paste("text/plain", [], declared: GherkinScenarios.MaxPasteBytes + 1);

        var result = await CaseEndpoints.ParseGherkinAsync(Project, http, null!, CancellationToken.None);

        Assert.That(await StatusOfAsync(result), Is.EqualTo(413));
    }

    [Test]
    public async Task Should_Answer413_When_TheBodyIsOverTheCapAndNoLengthWasDeclared()
    {
        var http = Paste("text/plain; charset=utf-8", new byte[GherkinScenarios.MaxPasteBytes + 1]);
        http.Request.ContentLength = null;

        var result = await CaseEndpoints.ParseGherkinAsync(Project, http, null!, CancellationToken.None);

        Assert.That(await StatusOfAsync(result), Is.EqualTo(413));
    }

    [Test]
    public void Should_SpellTheParseResultAsTheContract_When_ARowSetIsMapped()
    {
        var parsed = GherkinScenarios.Parse("@t\nFeature: F\n  Background:\n    Given a seed\n  Scenario: S\n    Given a captured payment\n    # data: order-1\n    * a neutral step\n");

        var result = CaseEndpoints.ContractOf(parsed);

        Assert.Multiple(() =>
        {
            Assert.That(result.Title, Is.EqualTo("S"));
            Assert.That(result.Tags, Is.EqualTo(new[] { "t" }));
            Assert.That(result.Background.Single().Title, Is.EqualTo("Given a seed"));
            Assert.That(result.Steps.Select(step => step.Keyword), Is.EqualTo(new StepKeyword?[] { StepKeyword.GIVEN, null }));
            Assert.That(result.Steps[0].TestData, Is.EqualTo("order-1"));
        });
    }

    [TestCase("""{}""")]
    [TestCase("""{"mode":"PREVIEW"}""")]
    [TestCase("""{"mode":"WHENEVER","onExisting":"SKIP"}""")]
    public async Task Should_AnswerTheTwoFieldMessageBeforeLookingAtTheProject_When_TheModesAreNotBothValid(string json)
    {
        using var document = JsonDocument.Parse(json);

        var result = await FeatureImportEndpoints.RunAsync(Project, document.RootElement.Clone(), new DefaultHttpContext(), null!, CancellationToken.None);

        var http = new DefaultHttpContext { Response = { Body = new MemoryStream() } };
        await result.ExecuteAsync(http);
        http.Response.Body.Position = 0;
        var text = Encoding.UTF8.GetString(((MemoryStream)http.Response.Body).ToArray());
        Assert.Multiple(() =>
        {
            Assert.That(http.Response.StatusCode, Is.EqualTo(400));
            Assert.That(text, Does.Contain("Send PREVIEW or APPLY.").And.Contain("Send SKIP or UPDATE."));
        });
    }

    private static async Task<(int Status, string Body)> RenderedAsync(IResult result)
    {
        var http = new DefaultHttpContext { Response = { Body = new MemoryStream() } };
        await result.ExecuteAsync(http);
        return (http.Response.StatusCode, Encoding.UTF8.GetString(((MemoryStream)http.Response.Body).ToArray()));
    }

    [Test]
    public void Should_AnswerABodilessFourOhFour_When_TheProjectIsNotVisible()
    {
        Assert.That(FeatureImportEndpoints.Respond(new ImportOutcome.NotFound()), Is.InstanceOf<NotFound>());
    }

    [Test]
    public async Task Should_AnswerTheFieldErrors_When_TheRequestShapeIsRefused()
    {
        var errors = new Dictionary<string, IReadOnlyList<string>> { ["files"] = ["Send at least one .feature file."] };

        var (status, body) = await RenderedAsync(FeatureImportEndpoints.Respond(new ImportOutcome.Invalid(errors)));

        Assert.Multiple(() =>
        {
            Assert.That(status, Is.EqualTo(400));
            Assert.That(body, Does.Contain("Send at least one .feature file."));
        });
    }

    [TestCase(false, "That key was taken")]
    [TestCase(true, "A Background step was created by somebody else")]
    public async Task Should_AnswerAConflictThatNamesWhatWasRaced_When_AKeyWasTaken(bool condition, string title)
    {
        var (status, body) = await RenderedAsync(FeatureImportEndpoints.Respond(new ImportOutcome.Raced(condition)));

        Assert.Multiple(() =>
        {
            Assert.That(status, Is.EqualTo(409));
            Assert.That(body, Does.Contain(title));
        });
    }

    [Test]
    public void Should_AnswerThePlanAsATwoHundred_When_TheImportRan()
    {
        var plan = new FeatureImportPlan(false, [], FeatureImportPlanMode.PREVIEW, [], [], [], new ImportTotals(0, 0, 0, 0));

        var result = FeatureImportEndpoints.Respond(new ImportOutcome.Planned(plan));

        Assert.Multiple(() =>
        {
            Assert.That(((IStatusCodeHttpResult)result).StatusCode, Is.EqualTo(200));
            Assert.That(((IValueHttpResult)result).Value, Is.SameAs(plan));
        });
    }

    [Test]
    public void Should_BeTheRouteTheContractNames_When_TheImportIsMapped()
    {
        Assert.That(FeatureImportEndpoints.Route, Is.EqualTo("/projects/{projectId:guid}/feature-imports"));
    }
}

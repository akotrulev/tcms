using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Repository;

/// <summary>
/// <c>POST …/cases/parse-gherkin</c>, <c>POST …/cases/render-gherkin</c> and <c>GET …/cases/{caseId}/feature</c>: text in, rows out, and
/// back again. Ported from <c>backend/src/test/java/com/tcms/repository/CaseGherkinEndpointTest.java</c>, one .NET group of tests per Java
/// nested class (<c>Rendering_</c>, <c>Parsing_</c>, <c>RefusalLine_</c>, <c>RenderingADraft_</c>, <c>RoundTrip_</c>), plus the <c>Gate_</c> test
/// each endpoint owes without a token.
/// </summary>
/// <remarks>
/// What the Java class caught: a parser failure answered as a 500 (each of the four refusals is asserted on its status, its <c>type</c>, its
/// <c>errors.text</c> and its <c>line</c>, because a stub answering 400 to everything passes a test that checks the status alone); a render that
/// drops what Gherkin has no syntax for (<c>expectedResult</c>, <c>testData</c> and the <c>POST</c> conditions leave as comments, and the assertions
/// name those lines); a <c>STRUCTURED</c> case refused; a zero-row legacy case rendering an empty scenario; and the paste endpoint gated on more
/// than project visibility. The text goes out as <c>text/plain</c> and comes back as <c>text/plain</c>: never inside a JSON string.
/// </remarks>
[TestFixture]
[Category("BothBackends")]
public sealed class CaseGherkinEndpointTests : BothBackendsTest
{
    private const string FullPaste = """
        @smoke
        Feature: Refunds

          Background:
            Given the operator is signed in
            And the ledger is open

          @ledger
          Scenario: A refund lands on the ledger
            the ledger is the record

            Given a captured payment
            # data: order-42
            When I refund it
            Then the balance falls
        """;

    private const string SyntaxError = """
        Feature: F
          Scenario: S
            Given a captured payment
          this line is not anything
        """;

    private const string Outline = """
        Feature: F

          Scenario Outline: a template
            Given a balance of <amount>

            Examples:
              | amount |
              | 10     |
        """;

    private const string TwoScenarios = """
        Feature: F
          Scenario: A
            Given a captured payment
          Scenario: B
            Given a second payment
        """;

    private CaseGherkinWorld world = null!;
    private string engineer = string.Empty;
    private string noGrant = string.Empty;

    private CaseLifecycleWorld Crew => world.Crew;

    [SetUp]
    public async Task SeedTheCases()
    {
        world = await new CaseGherkinSeeder(Seed).SeedAsync(Cancellation);
        engineer = await IssuedSessionAsync(Crew.Engineer, Crew.Acme);
        noGrant = await IssuedSessionAsync(Crew.NoGrant, Crew.Acme);
    }

    [Test]
    public async Task Rendering_Should_GiveEveryConstructTheCaseCarriesALineInTheText()
    {
        var feature = await Api.Cases(engineer).FeatureAsync(Crew.Banking, world.GherkinCase, HttpStatusCode.OK, Cancellation);

        var expected = new[]
        {
            "@refunds @smoke",
            "Feature: Refunds",
            "  Background:",
            "    Given the operator is signed in",
            "    And the ledger is open",
            "  Scenario: A refund lands on the ledger",
            "    the ledger is the record of what happened",
            "    Given a captured payment of 100 EUR",
            "    # data: order-42",
            "    When I refund it",
            "      \"\"\"",
            "      {\"amount\": 100}",
            "      \"\"\"",
            "    Then the ledger shows a credit",
            "      | line | amount |",
            "      | credit | 100 |",
            "    # expected: the balance falls by 100",
            "    # postconditions:",
            "    #   Reset the test payment data",
        };
        Assert.That(FeatureText.MatchedInOrder(feature, expected), Is.EqualTo(expected.Length), $"the rendered case was:\n{feature}");
    }

    [Test]
    public async Task Rendering_Should_ServeAFileACucumberRunnerCanSave_When_ACaseIsRendered()
    {
        var response = await Api.Cases(engineer).FeatureRawAsync(Crew.Banking, world.GherkinCase, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        Assert.Multiple(() =>
        {
            Assert.That(response.ContentType, Does.StartWith("text/plain"), "a JSON string of escaped newlines is one nobody can paste into a suite");
            Assert.That(ApiClient.Header(response, "Content-Disposition"), Is.EqualTo("inline; filename=\"E3OLB-1.feature\""), "named after the case, not after the path segment");
        });
    }

    [Test]
    public async Task Rendering_Should_RenderAStructuredCaseWithStar_When_NoStepCarriesAKeyword()
    {
        var feature = await Api.Cases(engineer).FeatureAsync(Crew.Banking, world.StructuredCase, HttpStatusCode.OK, Cancellation);

        var expected = new[] { "    * Open the ledger", "    * Read the closing balance" };
        Assert.Multiple(() =>
        {
            Assert.That(FeatureText.MatchedInOrder(feature, expected), Is.EqualTo(expected.Length), $"`*` is Gherkin's format-neutral keyword; refusing would make the action present on some cases and an error on others. Rendered:\n{feature}");
            Assert.That(feature, Does.Not.Contain("Given ").And.Not.Contain("When ").And.Not.Contain("Then "));
        });
    }

    [Test]
    public async Task Rendering_Should_ServeTheStoredScenarioVerbatim_When_ALegacyCaseHasNoStepRows()
    {
        var feature = await Api.Cases(engineer).FeatureAsync(Crew.Banking, world.LegacyCase, HttpStatusCode.OK, Cancellation);

        Assert.That(feature, Is.EqualTo(CaseGherkinSeeder.LegacyBlob), "an empty `Scenario:` would tell a reader the case has no procedure while the detail screen is still showing them one");
    }

    [Test]
    public async Task Rendering_Should_Answer404WithNoBody_When_TheCaseIsInAProjectTheCallerWasNotGranted()
    {
        var response = await Api.Cases(engineer).FeatureRawAsync(Crew.Locked, world.MobileCase, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That(ApiClient.Body(response), Is.Empty, "§6t — a body explaining a 404 is an oracle even when it is generic");
    }

    [Test]
    public async Task Gate_Should_Answer401_When_NoTokenAsksForTheFeature()
    {
        var response = await Api.Cases(string.Empty).FeatureRawAsync(Crew.Banking, world.GherkinCase, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Parsing_Should_ServeTheTitleObjectiveTagsBackgroundAndRows_When_TheTextParses()
    {
        var parsed = await Api.Cases(engineer).ParseGherkinAsync(Crew.Banking, FullPaste, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(parsed.Title, Is.EqualTo("A refund lands on the ledger"));
            Assert.That(parsed.Objective, Is.EqualTo("the ledger is the record"));
            Assert.That(parsed.Tags, Is.EqualTo(new[] { "smoke", "ledger" }));
            Assert.That(parsed.Background, Has.Count.EqualTo(2));
            Assert.That(parsed.Background[0].Title, Is.EqualTo("Given the operator is signed in"), "AM1 — one entry per Background STEP, not one blob for the block");
            Assert.That(parsed.Background[1].Body, Is.EqualTo(new[] { "And the ledger is open" }));
            Assert.That(parsed.Steps, Has.Count.EqualTo(3));
            Assert.That(parsed.Steps[0].Keyword, Is.EqualTo(StepKeyword.GIVEN));
            Assert.That(parsed.Steps[0].Action, Is.EqualTo("a captured payment"));
            Assert.That(parsed.Steps[0].TestData, Is.EqualTo("order-42"), "`# data:` is how a field Gherkin cannot spell survives the text");
            Assert.That(parsed.Steps[0].Id, Is.Null, "nothing was created, so nothing has an id");
        });
    }

    [Test]
    public async Task Parsing_Should_Answer400NamingTheLineAndTheColumn_When_ALineIsNotGherkin()
    {
        var response = await Api.Cases(engineer).ParseGherkinRawAsync(Crew.Banking, SyntaxError, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), "never a 500: " + response.Content);
        var problem = ApiClient.Deserialize<Problem>(response);
        Assert.Multiple(() =>
        {
            Assert.That(problem.Status, Is.EqualTo(400));
            Assert.That(problem.Type, Is.EqualTo("gherkin-syntax"));
            Assert.That(problem.Errors!["text"][0], Does.StartWith("Line 4, column 3: "), "`text` is what the paste dialog's textarea is bound to, so the SPA lands the sentence beside the box");
        });
    }

    [Test]
    public async Task Parsing_Should_Answer400OfItsOwnType_When_TheTextIsAScenarioOutline()
    {
        var response = await Api.Cases(engineer).ParseGherkinRawAsync(Crew.Banking, Outline, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        var problem = ApiClient.Deserialize<Problem>(response);
        Assert.Multiple(() =>
        {
            Assert.That(problem.Type, Is.EqualTo("gherkin-outline"));
            Assert.That(problem.Errors!["text"][0], Is.EqualTo("Line 3: Scenario Outline is not supported yet — expand the examples into separate scenarios"));
        });
    }

    [Test]
    public async Task Parsing_Should_Answer400OfItsOwnType_When_TheTextHoldsTwoScenarios()
    {
        var response = await Api.Cases(engineer).ParseGherkinRawAsync(Crew.Banking, TwoScenarios, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        var problem = ApiClient.Deserialize<Problem>(response);
        Assert.Multiple(() =>
        {
            Assert.That(problem.Type, Is.EqualTo("gherkin-many-scenarios"));
            Assert.That(problem.Errors!["text"][0], Is.EqualTo("This text holds 2 scenarios; paste one, or import the file"));
        });
    }

    [Test]
    public async Task Parsing_Should_Answer400OfItsOwnType_When_TheTextHoldsNoStep()
    {
        var response = await Api.Cases(engineer).ParseGherkinRawAsync(Crew.Banking, "# nothing\n", Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        var problem = ApiClient.Deserialize<Problem>(response);
        Assert.Multiple(() =>
        {
            Assert.That(problem.Type, Is.EqualTo("gherkin-empty"), "the remedies differ: paste one scenario, versus write something");
            Assert.That(problem.Errors!["text"][0], Is.EqualTo("No steps found"));
        });
    }

    [Test]
    public async Task Parsing_Should_Answer413BeforeParsing_When_TheTextIsOverTheCap()
    {
        var oversized = string.Concat(Enumerable.Repeat("Given a step\n", 30_000));

        var response = await Api.Cases(engineer).ParseGherkinRawAsync(Crew.Banking, oversized, Cancellation);

        Assert.That(oversized.Length, Is.GreaterThan(256 * 1024), "the fixture must stay over the cap or this arm cannot fail");
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.RequestEntityTooLarge), response.Content);
        Assert.That(ApiClient.Deserialize<Problem>(response).Type, Is.EqualTo("payload-too-large"));
    }

    [Test]
    public async Task Parsing_Should_Answer415_When_TheBodyIsJson()
    {
        var response = await Api.Cases(engineer).ParseGherkinRawAsync(Crew.Banking, "{\"text\":\"Given a step\"}", ContentType.Json, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.UnsupportedMediaType), "without `consumes`, the JSON document would be bound as the scenario text");
    }

    [Test]
    public async Task Gate_Should_Answer404WithNoBody_When_AMemberWithNoGrantPastes()
    {
        var response = await Api.Cases(noGrant).ParseGherkinRawAsync(Crew.Banking, "Given a captured payment\n", Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "it writes nothing, so it takes the READ gate; an endpoint gated on nothing is one any member can drive against any project id");
        Assert.That(ApiClient.Body(response), Is.Empty);
    }

    [Test]
    public async Task Gate_Should_Answer401_When_NoTokenPastes()
    {
        var response = await Api.Cases(string.Empty).ParseGherkinRawAsync(Crew.Banking, "Given a captured payment\n", Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task RefusalLine_Should_BeTheParsersOwnLine_When_ALineIsNotGherkin()
    {
        var response = await Api.Cases(engineer).ParseGherkinRawAsync(Crew.Banking, SyntaxError, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.Deserialize<Problem>(response).Line, Is.EqualTo(4), "the same 4 the sentence names: one Location read twice, never a number parsed back out of the prose");
    }

    [Test]
    public async Task RefusalLine_Should_BeTheOutlinesLine_When_TheTextIsAScenarioOutline()
    {
        var response = await Api.Cases(engineer).ParseGherkinRawAsync(Crew.Banking, Outline, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.Deserialize<Problem>(response).Line, Is.EqualTo(3));
    }

    [Test]
    public async Task RefusalLine_Should_PointAtTheSecondScenario_When_TheTextHoldsTwo()
    {
        var response = await Api.Cases(engineer).ParseGherkinRawAsync(Crew.Banking, TwoScenarios, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.Deserialize<Problem>(response).Line, Is.EqualTo(4), "the surplus, not the first: the first is the one the author is keeping");
    }

    [Test]
    public async Task RefusalLine_Should_BeLeftOut_When_TheTextHoldsNoStep()
    {
        var response = await Api.Cases(engineer).ParseGherkinRawAsync(Crew.Banking, "# nothing\n", Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.Deserialize<Problem>(response).Type, Is.EqualTo("gherkin-empty"));
            Assert.That(new ServedJson(ApiClient.Body(response)).Names(), Does.Not.Contain("line"), "a fabricated 1 would put a marker on a line the author has no reason to look at");
        });
    }

    [Test]
    public async Task RefusalLine_Should_BeLeftOutOfThe413_When_TheTextIsOverTheCap()
    {
        var response = await Api.Cases(engineer).ParseGherkinRawAsync(Crew.Banking, string.Concat(Enumerable.Repeat("Given a step\n", 30_000)), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.RequestEntityTooLarge), response.Content);
        Assert.That(new ServedJson(ApiClient.Body(response)).Names(), Does.Not.Contain("line"), "the refusal is about the whole body; no line in it is the problem");
    }

    [Test]
    public async Task RenderingADraft_Should_NameTheFeatureAfterTheSuite_When_TheEditorSendsASuiteId()
    {
        var text = await Api.Cases(engineer).RenderGherkinAsync(
            Crew.Banking,
            GherkinBodies.Draft("A refund lands", Crew.Refunds, [GherkinBodies.Step("GIVEN", "a captured payment")]),
            HttpStatusCode.OK,
            Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(text, Does.StartWith("Feature: Refunds\n"), "the editor does not hold the suite's name and must not be asked for it");
            Assert.That(text, Does.Contain("  Scenario: A refund lands\n"));
            Assert.That(text, Does.Contain("    Given a captured payment\n"));
        });
    }

    [Test]
    public async Task RenderingADraft_Should_RenderABareHeader_When_TheCaseIsUnfiled()
    {
        var text = await Api.Cases(engineer).RenderGherkinAsync(
            Crew.Banking,
            GherkinBodies.Draft("Nowhere in particular", null, [GherkinBodies.Step("GIVEN", "a captured payment")]),
            HttpStatusCode.OK,
            Cancellation);

        Assert.That(text, Does.StartWith("Feature: \n"));
    }

    [Test]
    public async Task RenderingADraft_Should_RenderPreconditionsAsBackground_When_TheEditorSendsConditionIds()
    {
        var body = GherkinBodies.Draft("A refund lands", Crew.Refunds, [GherkinBodies.Step("GIVEN", "a captured payment")])
            .With("preconditions", new[] { new CaseBody().With("conditionId", world.Precondition) });

        var text = await Api.Cases(engineer).RenderGherkinAsync(Crew.Banking, body, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(text, Does.Contain("  Background:\n"));
            Assert.That(text, Does.Contain("    Given the operator is signed in\n"), "the bodies are the library's, resolved server-side");
        });
    }

    [Test]
    public async Task RenderingADraft_Should_ParseBackToTheSameRows_When_ItIsRenderedThenParsed()
    {
        var once = await Api.Cases(engineer).RenderGherkinAsync(
            Crew.Banking,
            GherkinBodies.Draft(
                "A refund lands",
                Crew.Refunds,
                [GherkinBodies.Step("GIVEN", "a captured payment"), GherkinBodies.Step("THEN", "the balance falls", "the balance falls by 100")]),
            HttpStatusCode.OK,
            Cancellation);

        var parsed = await Api.Cases(engineer).ParseGherkinAsync(Crew.Banking, once, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(parsed.Title, Is.EqualTo("A refund lands"));
            Assert.That(parsed.Steps, Has.Count.EqualTo(2));
            Assert.That(parsed.Steps[1].ExpectedResult, Is.EqualTo("the balance falls by 100"));
        });
    }

    [Test]
    public async Task RenderingADraft_Should_Answer404WithNoBody_When_AMemberWithNoGrantRenders()
    {
        var body = GherkinBodies.Draft("T", null, []);

        var response = await Api.Cases(noGrant).RenderGherkinRawAsync(Crew.Banking, body, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "the READ gate and no write permission, as the paste has: it stores nothing");
        Assert.That(ApiClient.Body(response), Is.Empty);
    }

    [Test]
    public async Task RenderingADraft_Should_Answer401_When_NoTokenRenders()
    {
        var response = await Api.Cases(string.Empty).RenderGherkinRawAsync(Crew.Banking, GherkinBodies.Draft("T", null, []), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task RenderingADraft_Should_Answer413WithThePastesSlug_When_TheDocumentIsOverTheCap()
    {
        var steps = Enumerable.Range(0, 20_000).Select(index => GherkinBodies.Step("GIVEN", $"a captured payment {index}"));

        var response = await Api.Cases(engineer).RenderGherkinRawAsync(Crew.Banking, GherkinBodies.Draft("Large", null, steps), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.RequestEntityTooLarge), "the rendered document, not only the request, is over the cap");
        Assert.That(ApiClient.Deserialize<Problem>(response).Type, Is.EqualTo("payload-too-large"));
    }

    [Test]
    public async Task RenderingADraft_Should_Answer415_When_TheBodyIsText()
    {
        var response = await Api.Cases(engineer).RenderGherkinRawAsync(Crew.Banking, "Given a captured payment", ContentType.Plain, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.UnsupportedMediaType), "the mirror of the paste's arm: without `consumes`, Spring would bind something");
    }

    [Test]
    public async Task RoundTrip_Should_ParseTheRenderedCaseBackToTheRowsItWasRenderedFrom()
    {
        var feature = await Api.Cases(engineer).FeatureAsync(Crew.Banking, world.GherkinCase, HttpStatusCode.OK, Cancellation);

        var parsed = await Api.Cases(engineer).ParseGherkinAsync(Crew.Banking, feature, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(parsed.Title, Is.EqualTo("A refund lands on the ledger"));
            Assert.That(parsed.Steps, Has.Count.EqualTo(3));
            Assert.That(parsed.Steps[0].TestData, Is.EqualTo("order-42"));
            Assert.That(parsed.Steps[1].DocString, Is.EqualTo("{\"amount\": 100}"));
            Assert.That(parsed.Steps[2].ExpectedResult, Is.EqualTo("the balance falls by 100"));
            Assert.That(parsed.Background, Has.Count.EqualTo(2));
            Assert.That(parsed.Tags, Is.EqualTo(new[] { "refunds", "smoke" }), "a text a Cucumber runner accepts and this product then cannot read back is an export rather than a view");
        });
    }
}

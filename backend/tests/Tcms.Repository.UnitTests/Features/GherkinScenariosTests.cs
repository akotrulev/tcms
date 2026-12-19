using Tcms.Repository.Features;

namespace Tcms.Repository.UnitTests.Features;

/// <summary>
/// <c>GherkinScenarios</c> as a pure function: the parser, its inverse, and the property that the two agree. Ported from the Java
/// <c>GherkinScenariosTest</c>, over the Java suite's own <c>everything.feature</c>, which is the contract with the library: a major bump that alters
/// any construct fails here, against a file this repository owns, rather than in a customer's import (plan 027 D2).
/// </summary>
[TestFixture]
public sealed class GherkinScenariosTests
{
    private const string Fixture = "Features/Gherkin/everything.feature";
    private const string FeatureName = "Everything the parser has to survive";

    private static string FixtureText => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, Fixture));

    /// <summary>
    /// The fixture carved into one parseable document per scenario: the parser refuses a text with more than one, which is one of the rules under test.
    /// Each text is the file's header (tags, <c>Feature:</c>, description, <c>Background:</c>) followed by exactly one scenario and its own tag lines.
    /// </summary>
    private static List<string> ScenarioTexts()
    {
        var lines = FixtureText.Split('\n');
        var first = Array.FindIndex(lines, line => line.Trim().StartsWith("Scenario", StringComparison.Ordinal));
        Assert.That(first, Is.GreaterThanOrEqualTo(0), "everything.feature has no scenario at all");
        while (first > 0 && lines[first - 1].Trim().StartsWith('@'))
        {
            first--;
        }

        var starts = new List<int>();
        for (var index = first; index < lines.Length; index++)
        {
            if (!lines[index].Trim().StartsWith("Scenario", StringComparison.Ordinal))
            {
                continue;
            }

            var start = index;
            while (start > first && lines[start - 1].Trim().StartsWith('@'))
            {
                start--;
            }

            starts.Add(start);
        }

        var header = string.Join('\n', lines.Take(first));
        return
        [
            .. starts.Select((start, index) =>
                header + "\n" + string.Join('\n', lines[start..(index + 1 < starts.Count ? starts[index + 1] : lines.Length)]) + "\n"),
        ];
    }

    private static string ScenarioNamed(string title) =>
        ScenarioTexts().FirstOrDefault(text => text.Contains("Scenario: " + title, StringComparison.Ordinal))
        ?? throw new AssertionException($"no scenario titled '{title}' in {Fixture}");

    public static IEnumerable<TestCaseData> RoundTrippable() =>
        ScenarioTexts().Where(text => !text.Contains("Scenario Outline:", StringComparison.Ordinal))
            .Select(text => new TestCaseData(text).SetName("Should_SurviveTheRoundTrip_When_TheScenarioIs(" + GherkinScenarios.Parse(text).Title + ")"));

    /// <summary>Every field a save keeps, as one string, so a failure prints both documents side by side.</summary>
    private static string Fingerprint(GherkinParsed parsed) =>
        $"title={parsed.Title}\nobjective={parsed.Objective}\ntags={string.Join(",", parsed.Tags)}\nbackground={string.Join(" // ", parsed.Background.Select(step => string.Join("|", step.Body)))}\n"
        + string.Concat(parsed.Steps.Select(step =>
            $"step {step.Keyword} | {step.Action} | data={step.TestData} | expected={step.ExpectedResult} | doc={step.DocString} | table={(step.DataTable is null ? "null" : string.Join(";", step.DataTable.Select(row => string.Join("|", row))))}\n"));

    private static GherkinSyntaxException Refusal(string text) =>
        Assert.Throws<GherkinSyntaxException>(() => GherkinScenarios.Parse(text))!;

    // ------------------------------------------------------------------ the round trip ----

    [TestCaseSource(nameof(RoundTrippable))]
    public void Should_LoseNothing_When_AScenarioGoesThroughTheTextAndBack(string text)
    {
        var once = GherkinScenarios.Parse(text);

        var twice = GherkinScenarios.Parse(GherkinScenarios.Render(once, FeatureName));

        Assert.That(Fingerprint(twice), Is.EqualTo(Fingerprint(once)), "a field was lost or changed by going through the text");
    }

    [Test]
    public void Should_StillCarryEveryConstruct_When_TheFixtureIsCarvedUp()
    {
        var texts = ScenarioTexts();

        Assert.Multiple(() =>
        {
            Assert.That(texts, Has.Count.GreaterThanOrEqualTo(6), "the carve-up has stopped matching the fixture");
            Assert.That(texts.Count(text => text.Contains("Scenario Outline:", StringComparison.Ordinal)), Is.EqualTo(1), "exactly one Outline, the one scenario the round trip excludes");
            Assert.That(FixtureText, Does.Contain("Background:").And.Contain("\"\"\"").And.Contain("| name").And.Contain("# expected:").And.Contain("# data:")
                .And.Contain("* one thing happens").And.Contain("Scenario Outline:").And.Contain("Examples:"));
        });
    }

    [Test]
    public void Should_ReadAPostconditionBlockBackAsNothing_When_ItIsParsed()
    {
        var parsed = GherkinScenarios.Parse(
            "Feature: F\n\n  Scenario: S\n    Given a captured payment\n    Then it is refunded\n\n    # postconditions:\n    #   Reset the test payment data\n    #   Sign the operator out\n");

        Assert.Multiple(() =>
        {
            Assert.That(parsed.Steps, Has.Count.EqualTo(2));
            Assert.That(parsed.Background, Is.Empty);
            Assert.That(parsed.Steps[1].ExpectedResult, Is.Null, "the block is not a continuation of the last step's expectation either");
        });
    }

    // ------------------------------------------------------------------ the constructs ----

    [Test]
    public void Should_MapAllFiveKeywords_When_AndAndButAreWritten()
    {
        var parsed = GherkinScenarios.Parse(ScenarioNamed("All five keywords, And and But included"));

        Assert.That(parsed.Steps.Select(step => step.Keyword), Is.EqualTo(new[] { "GIVEN", "AND", "WHEN", "BUT", "THEN" }));
    }

    [Test]
    public void Should_GiveAStarStepNoKeyword_When_ItIsFormatNeutral()
    {
        var parsed = GherkinScenarios.Parse(ScenarioNamed("Format-neutral steps"));

        Assert.That(parsed.Steps.Select(step => step.Keyword), Is.EqualTo(new string?[] { null, null }), "the dialect lists * under EVERY keyword, so a wrong order reads it as Given");
    }

    [Test]
    public void Should_KeepADocStringsIndentationAndLineBreaks_When_ItIsParsed()
    {
        var step = GherkinScenarios.Parse(ScenarioNamed("Block arguments")).Steps[0];

        Assert.Multiple(() =>
        {
            Assert.That(step.DocString, Is.EqualTo("{\"id\": 7,\n \"name\": \"a doc string keeps its own indentation\"}"));
            Assert.That(step.DataTable, Is.Null);
            Assert.That(step.TestData, Is.Null, "one step, one data spelling: ck_test_step_one_data");
        });
    }

    [Test]
    public void Should_UnescapeADataTableOnTheWayInAndReEscapeItOnTheWayOut_When_ItRoundTrips()
    {
        var parsed = GherkinScenarios.Parse(ScenarioNamed("Block arguments"));
        var step = parsed.Steps[1];

        Assert.That(
            step.DataTable!.Select(row => row.ToArray()).ToArray(),
            Is.EqualTo(new[]
            {
                new[] { "name", "value" },
                new[] { "a pipe", "a|b" },
                new[] { "a backlash", "a\\b" },
                new[] { "a newline", "a\nb" },
            }));

        // The escaping order is the assertion: escaping the pipe before the backslash grows a cell containing one on every round trip.
        var again = GherkinScenarios.Parse(GherkinScenarios.Render(parsed, FeatureName)).Steps[1].DataTable!;
        Assert.That(again.Select(row => row.ToArray()).ToArray(), Is.EqualTo(step.DataTable!.Select(row => row.ToArray()).ToArray()));
    }

    [Test]
    public void Should_FillTheTwoFieldsGherkinCannotSpell_When_TheCommentsAreRead()
    {
        var steps = GherkinScenarios.Parse(ScenarioNamed("The two fields Gherkin has no syntax for")).Steps;

        Assert.Multiple(() =>
        {
            Assert.That(steps[0].TestData, Is.EqualTo("alice / hunter2"));
            Assert.That(steps[1].ExpectedResult, Is.EqualTo("the dashboard opens within two seconds"));
            Assert.That(steps[2].ExpectedResult, Is.Null, "a comment belongs to the step ABOVE it, so the last step gets neither");
        });
    }

    [Test]
    public void Should_JoinAMultiLineValue_When_ContinuationLinesFollowTheComment()
    {
        var parsed = GherkinScenarios.Parse("Scenario: S\n  Given a refund is requested\n  # expected: the balance falls\n  #   and an audit row is written\n");

        Assert.That(parsed.Steps[0].ExpectedResult, Is.EqualTo("the balance falls\nand an audit row is written"));
    }

    [Test]
    public void Should_StopAContinuationAtAnOrdinaryComment_When_OneFollowsTheValue()
    {
        var parsed = GherkinScenarios.Parse("Scenario: S\n  Given a refund is requested\n  # expected: the balance falls\n  # just a note\n  And it is logged\n  # data: order-9\n");

        Assert.Multiple(() =>
        {
            Assert.That(parsed.Steps[0].ExpectedResult, Is.EqualTo("the balance falls"));
            Assert.That(parsed.Steps[1].TestData, Is.EqualTo("order-9"));
        });
    }

    [Test]
    public void Should_ReadOneEntryPerBackgroundStep_When_TheBackgroundHasTwo()
    {
        var parsed = GherkinScenarios.Parse(ScenarioNamed("Plain steps"));

        Assert.Multiple(() =>
        {
            Assert.That(parsed.Background.Select(step => step.Title), Is.EqualTo(new[] { "Given the seed catalogue is loaded", "And a signed-in test engineer" }), "a Background is N preconditions in this product's model");
            Assert.That(parsed.Background[0].Body, Is.EqualTo(new[] { "Given the seed catalogue is loaded" }), "the body opens with the step itself");
        });
    }

    [Test]
    public void Should_MergeFeatureTagsAndScenarioTagsInThatOrderWithoutTheAt_When_TheyAreRead()
    {
        Assert.That(GherkinScenarios.Parse(ScenarioNamed("Plain steps")).Tags, Is.EqualTo(new[] { "catalogue", "regression", "plain" }));
    }

    [Test]
    public void Should_KeepASharedTagOnce_When_FeatureAndScenarioBothCarryIt()
    {
        var parsed = GherkinScenarios.Parse("@smoke\nFeature: F\n  @smoke @fast\n  Scenario: S\n    Given a step\n");

        Assert.That(parsed.Tags, Is.EqualTo(new[] { "smoke", "fast" }));
    }

    [Test]
    public void Should_DedentTheObjective_When_TheFileIndentsIt()
    {
        Assert.That(
            GherkinScenarios.Parse(ScenarioNamed("Block arguments")).Objective,
            Is.EqualTo("the objective, which runs to two lines\nand this is its second one"));
    }

    [Test]
    public void Should_FlattenARule_When_ItWrapsTheSingleScenario()
    {
        var parsed = GherkinScenarios.Parse("Feature: F\n  Rule: refunds are logged\n    Scenario: S\n      Given a captured payment\n");

        Assert.Multiple(() =>
        {
            Assert.That(parsed.Title, Is.EqualTo("S"));
            Assert.That(parsed.Steps, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public void Should_ReadARulesBackgroundToo_When_TheRuleCarriesOne()
    {
        var parsed = GherkinScenarios.Parse("Feature: F\n  Rule: R\n    Background:\n      Given the rule is on\n    Scenario: S\n      Given a step\n");

        Assert.That(parsed.Background.Select(step => step.Title), Is.EqualTo(new[] { "Given the rule is on" }));
    }

    // ------------------------------------------------------------------ the shapes a paste arrives in ----

    [Test]
    public void Should_ParseABareStepListWithNoTitle_When_ThatIsAllThatWasPasted()
    {
        var parsed = GherkinScenarios.Parse("Given a captured payment\nWhen I refund it\nThen the balance falls\n");

        Assert.Multiple(() =>
        {
            Assert.That(parsed.Steps, Has.Count.EqualTo(3));
            Assert.That(parsed.Title, Is.Null, "inventing a title would put a value in the editor's title field that nobody typed");
        });
    }

    [Test]
    public void Should_NotReadALoneScenarioBlockAsTwoScenarios_When_ItIsPasted()
    {
        var parsed = GherkinScenarios.Parse("Scenario: A refund lands on the ledger\n  Given a captured payment\n  Then it is refunded\n");

        Assert.Multiple(() =>
        {
            Assert.That(parsed.Title, Is.EqualTo("A refund lands on the ledger"));
            Assert.That(parsed.Steps, Has.Count.EqualTo(2));
        });
    }

    [Test]
    public void Should_HonourTheDeclaredDialect_When_ALanguageHeaderIsPresent()
    {
        var parsed = GherkinScenarios.Parse(
            "# language: de\nFunktionalität: Erstattungen\n  Szenario: Eine Erstattung wird gebucht\n    Angenommen eine erfasste Zahlung\n    Und ein angemeldeter Tester\n    Wenn ich sie erstatte\n    Aber sonst ändert sich nichts\n    Dann sinkt der Saldo\n");

        Assert.That(parsed.Steps.Select(step => step.Keyword), Is.EqualTo(new[] { "GIVEN", "AND", "WHEN", "BUT", "THEN" }));
    }

    [Test]
    public void Should_MoveTheHeaderAndHoldTheDialect_When_ABareListIsInAnotherDialect()
    {
        var parsed = GherkinScenarios.Parse("# language: de\nAngenommen eine erfasste Zahlung\nDann sinkt der Saldo\n");

        Assert.That(parsed.Steps.Select(step => step.Keyword), Is.EqualTo(new[] { "GIVEN", "THEN" }));
    }

    [Test]
    public void Should_RefuseAsSyntax_When_TheDeclaredLanguageIsUnknown()
    {
        var refused = Refusal("# language: zz\nGiven a captured payment\n");

        Assert.That(refused.Reason, Is.EqualTo(GherkinRefusal.Syntax));
    }

    // ------------------------------------------------------------------ the four refusals ----

    [Test]
    public void Should_NameTheLineAndColumn_When_ALineIsNotGherkin()
    {
        var refused = Refusal("Feature: F\n  Scenario: S\n    Given a captured payment\n  this line is not anything\n");

        Assert.Multiple(() =>
        {
            Assert.That(refused.Reason, Is.EqualTo(GherkinRefusal.Syntax));
            Assert.That(refused.Type, Is.EqualTo("gherkin-syntax"));
            Assert.That(refused.Message, Does.StartWith("Line 4, column 3: ").And.Not.Contain("(4:3)"), "the library's own `(4:3):` is a spelling no end user reads");
            Assert.That(refused.Line, Is.EqualTo(4));
        });
    }

    [Test]
    public void Should_RefuseAnOutlineWithItsLine_When_ItHasExamples()
    {
        var refused = Refusal("Feature: F\n\n  Scenario Outline: a template\n    Given a balance of <amount>\n\n    Examples:\n      | amount |\n      | 10     |\n");

        Assert.Multiple(() =>
        {
            Assert.That(refused.Reason, Is.EqualTo(GherkinRefusal.Outline));
            Assert.That(refused.Message, Is.EqualTo("Line 3: Scenario Outline is not supported yet — expand the examples into separate scenarios"));
            Assert.That(refused.Line, Is.EqualTo(3));
        });
    }

    [Test]
    public void Should_RefuseAnOutlineWhoseExamplesAreStillToBeWritten_When_OnlyTheKeywordIsThere()
    {
        // The keyword and the examples are BOTH checked: neither alone is enough, or `Given <input>` would pass as a literal step.
        var refused = Refusal("Feature: F\n  Scenario Outline: a template\n    Given a balance of <amount>\n");

        Assert.That(refused.Reason, Is.EqualTo(GherkinRefusal.Outline));
    }

    [Test]
    public void Should_RefuseTwoScenariosAtTheSecondOnesLine_When_TheTextHoldsTwo()
    {
        var refused = Refusal("Feature: F\n  Scenario: A\n    Given a captured payment\n  Scenario: B\n    Given a second payment\n");

        Assert.Multiple(() =>
        {
            Assert.That(refused.Reason, Is.EqualTo(GherkinRefusal.ManyScenarios));
            Assert.That(refused.Message, Is.EqualTo("This text holds 2 scenarios; paste one, or import the file"));
            Assert.That(refused.Line, Is.EqualTo(4), "the surplus, not the first: the first is the one the author is keeping");
        });
    }

    [TestCase("")]
    [TestCase("# just a note\n")]
    [TestCase("Feature: F\n  Background:\n    Given a captured payment\n")]
    public void Should_RefuseWithNoStepsFound_When_NothingParsesToAScenario(string nothing)
    {
        // The Background-only document PARSED and simply has no scenario: wrapping it would bury its Feature: line inside a synthetic scenario,
        // where it reads as a description, and the refusal would become a plausible success.
        var refused = Refusal(nothing);

        Assert.Multiple(() =>
        {
            Assert.That(refused.Reason, Is.EqualTo(GherkinRefusal.Empty));
            Assert.That(refused.Message, Is.EqualTo("No steps found"));
            Assert.That(refused.Line, Is.Null, "a fabricated 1 would put a marker on a line the author has no reason to look at");
        });
    }

    [Test]
    public void Should_RefuseAScenarioWithNoSteps_When_ItIsTheOnlyOne()
    {
        var refused = Refusal("Feature: F\n  Scenario: S\n");

        Assert.That(refused.Reason, Is.EqualTo(GherkinRefusal.Empty));
    }

    [Test]
    public void Should_TreatNullAsTheEmptyPaste_When_NothingWasSent()
    {
        Assert.That(Assert.Throws<GherkinSyntaxException>(() => GherkinScenarios.Parse(null))!.Reason, Is.EqualTo(GherkinRefusal.Empty));
    }

    [TestCase("Syntax", "gherkin-syntax", "That is not valid Gherkin")]
    [TestCase("Outline", "gherkin-outline", "Scenario Outline is not supported yet")]
    [TestCase("ManyScenarios", "gherkin-many-scenarios", "More than one scenario")]
    [TestCase("Empty", "gherkin-empty", "No steps found")]
    public void Should_CarryOneTypeAndOneTitlePerRefusal_When_TheEndpointAnswers(string reason, string type, string title)
    {
        var refused = new GherkinSyntaxException(Enum.Parse<GherkinRefusal>(reason), "x");

        Assert.Multiple(() =>
        {
            Assert.That(refused.Type, Is.EqualTo(type));
            Assert.That(refused.Title, Is.EqualTo(title));
        });
    }

    // ------------------------------------------------------------------ a whole file ----

    [Test]
    public void Should_ReadEveryScenarioWithItsOwnTextAndLine_When_AFileIsParsed()
    {
        var feature = GherkinScenarios.ParseFeature(FixtureText);

        Assert.Multiple(() =>
        {
            Assert.That(feature.Name, Is.EqualTo(FeatureName));
            Assert.That(feature.Scenarios.Count, Is.GreaterThanOrEqualTo(6));
            Assert.That(feature.Scenarios.Select(scenario => scenario.Line), Is.Ordered.Ascending);
            Assert.That(feature.Scenarios.Select(scenario => scenario.Source), Has.All.StartsWith("  Scenario").Or.StartsWith("  @").Or.Contain("Scenario"));
            Assert.That(feature.Scenarios.Single(scenario => scenario.Refusal is not null).Refusal, Is.EqualTo("Scenario Outline is not supported yet"));
            Assert.That(feature.Scenarios.Single(scenario => scenario.Refusal is not null).Steps, Is.Empty, "a refused scenario carries no steps");
        });
    }

    [Test]
    public void Should_CutAScenariosTextAtTheNextThingThatStarts_When_ItHasABlockArgumentAndAComment()
    {
        var feature = GherkinScenarios.ParseFeature(
            "Feature: F\n\n  Scenario: First\n    Given a payload\n      \"\"\"\n      body\n      \"\"\"\n    # expected: it is stored\n\n  Scenario: Second\n    Given another\n");

        Assert.Multiple(() =>
        {
            Assert.That(feature.Scenarios[0].Source, Is.EqualTo("  Scenario: First\n    Given a payload\n      \"\"\"\n      body\n      \"\"\"\n    # expected: it is stored"));
            Assert.That(feature.Scenarios[0].Steps[0].ExpectedResult, Is.EqualTo("it is stored"));
            Assert.That(feature.Scenarios[1].Steps[0].ExpectedResult, Is.Null);
        });
    }

    [Test]
    public void Should_PrefixTheObjectiveAndJoinTheTagsAndBackgrounds_When_AScenarioIsInARule()
    {
        var feature = GherkinScenarios.ParseFeature(
            "@top\nFeature: F\n  Background:\n    Given the feature setup\n\n  @ruled\n  Rule: Free over fifty\n    Orders over fifty ship free.\n\n    Background:\n      Given the rule setup\n\n    @inner\n    Scenario: Big order\n      The order is large.\n\n      Given a big order\n");

        var scenario = feature.Scenarios.Single();
        Assert.Multiple(() =>
        {
            Assert.That(scenario.Objective, Is.EqualTo("Rule: Free over fifty\nOrders over fifty ship free.\n\nThe order is large."));
            Assert.That(scenario.Tags, Is.EqualTo(new[] { "ruled", "inner" }));
            Assert.That(scenario.Background.Select(step => step.Title), Is.EqualTo(new[] { "Given the feature setup", "Given the rule setup" }), "the Rule's own Background follows the feature's");
        });
    }

    [Test]
    public void Should_KeepTheRuleAlone_When_AScenarioInARuleHasNoDescriptionOfItsOwn()
    {
        var feature = GherkinScenarios.ParseFeature("Feature: F\n  Rule: Only rule\n    Scenario: S\n      Given a step\n");

        Assert.That(feature.Scenarios.Single().Objective, Is.EqualTo("Rule: Only rule"));
    }

    [Test]
    public void Should_AnswerNoNameAndNoScenarios_When_TheFileHasNoFeature()
    {
        var feature = GherkinScenarios.ParseFeature("# nothing here\n");

        Assert.Multiple(() =>
        {
            Assert.That(feature.Name, Is.Null);
            Assert.That(feature.Scenarios, Is.Empty);
        });
    }

    [Test]
    public void Should_NotWrapAFile_When_ItDoesNotOpenWithAFeature()
    {
        var refused = Assert.Throws<GherkinSyntaxException>(() => GherkinScenarios.ParseFeature("Given a captured payment\n"))!;

        Assert.That(refused.Reason, Is.EqualTo(GherkinRefusal.Syntax));
    }

    [Test]
    public void Should_TreatANullFileAsEmpty_When_NoContentWasSent()
    {
        Assert.That(GherkinScenarios.ParseFeature(null).Name, Is.Null);
    }

    // ------------------------------------------------------------------ render ----

    [Test]
    public void Should_RenderABareHeader_When_TheFeatureHasNoName()
    {
        var text = GherkinScenarios.RenderInput(null, "T", null, [], [new GherkinStep("GIVEN", "a step", null, null, null, null)], [], []);

        Assert.That(text, Does.StartWith("Feature: \n\n  Scenario: T\n    Given a step\n"));
    }

    [Test]
    public void Should_RenderEveryConstructTheCaseCarries_When_TheDocumentIsComplete()
    {
        var text = GherkinScenarios.RenderInput(
            "Refunds",
            "A refund lands",
            "the ledger is the record\nof what happened",
            ["refunds", "smoke"],
            [
                new GherkinStep("GIVEN", "a captured payment", "order-42", null, null, null),
                new GherkinStep("WHEN", "I refund it", null, null, "{\"amount\": 100, \"note\": \"\"\"x\"\"\"}", null),
                new GherkinStep(null, "the ledger shows", null, "the balance falls\nby 100", null, [["line", "amount"], ["a|b", "1\\2"]]),
            ],
            [["Given the operator is signed in"]],
            [["Reset the test payment data"]]);

        Assert.That(
            text,
            Is.EqualTo(
                "@refunds @smoke\nFeature: Refunds\n\n  Background:\n    Given the operator is signed in\n\n  Scenario: A refund lands\n"
                + "    the ledger is the record\n    of what happened\n    Given a captured payment\n    # data: order-42\n    When I refund it\n      \"\"\"\n"
                + "      {\"amount\": 100, \"note\": \\\"\\\"\\\"x\\\"\\\"\\\"}\n      \"\"\"\n    * the ledger shows\n      | line | amount |\n      | a\\|b | 1\\\\2 |\n"
                + "    # expected: the balance falls\n    #   by 100\n\n    # postconditions:\n    #   Reset the test payment data\n"));
    }

    [Test]
    public void Should_RenderAnEmptyScenarioLine_When_TheTitleIsBlank()
    {
        var text = GherkinScenarios.RenderInput("F", "  ", null, [], [], [], []);

        Assert.That(text, Is.EqualTo("Feature: F\n\n  Scenario:\n"));
    }
}

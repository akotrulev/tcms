using Tcms.Http.Contract;
using Tcms.Repository.Cases;
using static Tcms.Repository.UnitTests.Cases.CaseEditFixtures;

namespace Tcms.Repository.UnitTests.Cases;

/// <summary>
/// The Java <c>CaseEditTest</c>: <see cref="CaseEdit.Validate"/> as a pure function — the §255 lens rules, in process. The endpoint tests
/// keep the arms that prove the sentences reach the wire keyed on <c>steps</c>; this proves the arithmetic. Errors are collected, never
/// short-circuited: a scenario arrives by paste, so ten keyword-less rows must produce ten sentences in one answer.
/// </summary>
[TestFixture]
public sealed class CaseEditLensTests
{
    [Test]
    public void Should_NameTheStepNumber_When_AGherkinStepHasNoKeyword() =>
        Assert.That(
            ErrorsOf(Request(StepFormat.GHERKIN, Step("GIVEN", "a captured payment"), Step(null, "I refund it")))["steps"],
            Is.EqualTo(new[] { "Step 2 needs a keyword." }));

    [Test]
    public void Should_AcceptTheSamePayload_When_TheLensIsStructured() =>
        Assert.That(ErrorsOf(Request(StepFormat.STRUCTURED, Step(null, "Open the refund screen"), Step(null, "Submit"))), Is.Empty);

    [Test]
    public void Should_ReportOneSentenceNotTwo_When_TheKeywordIsUnrecognized() =>
        Assert.That(
            ErrorsOf(Request(StepFormat.GHERKIN, Step("Givne", "a captured payment")))["steps"],
            Is.EqualTo(new[] { "Step 1 has an unrecognized keyword." }));

    [Test]
    public void Should_ReportEveryBrokenRow_When_SeveralKeywordsAreMissing() =>
        Assert.That(
            ErrorsOf(Request(StepFormat.GHERKIN, Step(null, "a captured payment"), Step(null, "I refund it"), Step(null, "it is refunded")))["steps"],
            Is.EqualTo(new[] { "Step 1 needs a keyword.", "Step 2 needs a keyword.", "Step 3 needs a keyword." }));

    [TestCase("AND")]
    [TestCase("BUT")]
    [TestCase("and")]
    public void Should_RefuseAContinuationWithNothingToContinue_When_TheFirstGherkinStepIsAndOrBut(string keyword) =>
        Assert.That(
            ErrorsOf(Request(StepFormat.GHERKIN, Step(keyword, "a captured payment"), Step("THEN", "it is refunded")))["steps"],
            Is.EqualTo(new[] { "The first step cannot be And/But." }));

    [Test]
    public void Should_AcceptALaterAnd_When_TheLensIsGherkin() =>
        Assert.That(
            ErrorsOf(Request(StepFormat.GHERKIN, Step("GIVEN", "a captured payment"), Step("AND", "an open refund window"), Step("THEN", "it is refunded"))),
            Is.Empty);

    [Test]
    public void Should_LeaveALeadingAndAlone_When_TheLensIsStructured() =>
        Assert.That(ErrorsOf(Request(StepFormat.STRUCTURED, Step("AND", "a captured payment"))), Is.Empty);

    [Test]
    public void Should_RefuseTwoDataSpellings_When_TestDataAndADocStringTravelTogether() =>
        Assert.That(
            ErrorsOf(Request(StepFormat.STRUCTURED, Step(null, "Enter the amount") with { TestData = "100.00", DocString = "the whole captured amount" }))["steps"],
            Is.EqualTo(new[] { "Step 1 has more than one data field — keep test data, a doc string, or a table." }));

    [Test]
    public void Should_RefuseTwoDataSpellings_When_ADocStringAndATableTravelTogether() =>
        Assert.That(
            ErrorsOf(Request(StepFormat.GHERKIN, Step("GIVEN", "a request") with { DocString = "{}", DataTable = [["a"]] }))["steps"],
            Has.Count.EqualTo(1));

    [Test]
    public void Should_AcceptOneSpelling_When_TheStepCarriesATable() =>
        Assert.That(
            ErrorsOf(Request(StepFormat.STRUCTURED, Step(null, "Enter these") with { DataTable = [["id", "amount"], ["p-1", "100"]] }, Step(null, "Submit"))),
            Is.Empty);

    [Test]
    public void Should_NotCountAnEmptyTable_When_TheStepAlsoHasTestData() =>
        Assert.That(ErrorsOf(Request(StepFormat.STRUCTURED, Step(null, "Enter the amount") with { TestData = "100.00", DataTable = [] })), Is.Empty);

    [Test]
    public void Should_TreatBlankTextAsAbsent_When_ADocStringIsWhitespace() =>
        Assert.That(ErrorsOf(Request(StepFormat.STRUCTURED, Step(null, "Enter the amount") with { TestData = "100.00", DocString = "   " })), Is.Empty);

    [Test]
    public void Should_RefuseACellOverFourKiB_When_ItWouldBeTruncated() =>
        Assert.That(
            ErrorsOf(Request(StepFormat.STRUCTURED, Step(null, "Enter these") with { DataTable = [[new string('x', (4 * 1024) + 1)]] }))["steps"],
            Is.EqualTo(new[] { "A cell of the table on step 1 is longer than 4096 characters." }));

    [Test]
    public void Should_RefuseATableOverTwoHundredRows_When_ItIsTooLarge() =>
        Assert.That(
            ErrorsOf(Request(StepFormat.STRUCTURED, Step(null, "Enter these") with { DataTable = [.. Enumerable.Range(0, 201).Select(row => (IReadOnlyList<string?>?)new[] { $"row {row}" })] }))["steps"],
            Is.EqualTo(new[] { "The table on step 1 has more than 200 rows." }));

    [Test]
    public void Should_RefuseARowOverFiftyCells_When_ItIsTooWide() =>
        Assert.That(
            ErrorsOf(Request(StepFormat.STRUCTURED, Step(null, "Enter these") with { DataTable = [[.. Enumerable.Repeat("c", 51)]] }))["steps"],
            Is.EqualTo(new[] { "A row of the table on step 1 has more than 50 cells." }));

    [Test]
    public void Should_RefuseANullRow_When_TheTableHasAHole() =>
        Assert.That(
            ErrorsOf(Request(StepFormat.STRUCTURED, Step(null, "Enter these") with { DataTable = [null] }))["steps"],
            Is.EqualTo(new[] { "The table on step 1 has an empty row." }));

    [Test]
    public void Should_RefuseADocStringOverSixtyFourKiB_When_ItIsAFileNotAnArgument() =>
        Assert.That(
            ErrorsOf(Request(StepFormat.STRUCTURED, Step(null, "Enter it") with { DocString = new string('d', (64 * 1024) + 1) }))["steps"],
            Is.EqualTo(new[] { "The doc string on step 1 is longer than 65536 characters." }));

    [TestCase(StepFormat.STRUCTURED)]
    [TestCase(StepFormat.GHERKIN)]
    public void Should_AskForAStep_When_TheProcedureIsRequiredAndNoneWasSent(StepFormat format) =>
        Assert.That(
            ErrorsOf(Request(format), Context(CaseEdit.ProcedureRule.Required))["steps"],
            Is.EqualTo(new[] { "Add at least one step." }));

    [TestCase(StepFormat.STRUCTURED)]
    [TestCase(StepFormat.GHERKIN)]
    public void Should_AcceptAnEmptyProcedure_When_ItIsDeferred(StepFormat format) =>
        Assert.That(ErrorsOf(Request(format), Context(CaseEdit.ProcedureRule.Deferred)), Is.Empty);

    [Test]
    public void Should_NotAlsoAskForAStep_When_TheOnlyStepSentWasRefused() =>
        Assert.That(
            ErrorsOf(Request(StepFormat.STRUCTURED, Step(null, "   ")), Context(CaseEdit.ProcedureRule.Required))["steps"],
            Is.EqualTo(new[] { "Describe the action for step 1." }));

    [Test]
    public void Should_KeepTheSteps_When_TheLensIsGherkin()
    {
        var edit = ValidOf(Request(
            StepFormat.GHERKIN,
            Step("GIVEN", "a captured payment", StepOne) with { DocString = "settled at 10.01 EUR" },
            Step("THEN", "it is refunded"))).Edit;

        Assert.Multiple(() =>
        {
            Assert.That(edit.Steps, Has.Count.EqualTo(2));
            Assert.That(edit.Steps[0].Keyword, Is.EqualTo(StepKeyword.GIVEN));
            Assert.That(edit.Steps[0].DocString, Is.EqualTo("settled at 10.01 EUR"));
            Assert.That(edit.Steps[0].Id, Is.EqualTo(StepOne));
        });
    }

    [Test]
    public void Should_KeepACellsWhitespace_When_TheTableIsNormalized() =>
        Assert.That(
            ValidOf(Request(StepFormat.STRUCTURED, Step(null, "Enter these") with { DataTable = [["  padded  "]] })).Edit.Steps[0].DataTable![0],
            Is.EqualTo(new[] { "  padded  " }));

    [Test]
    public void Should_TurnANullCellIntoAnEmptyString_When_TheRowHasAHole() =>
        Assert.That(
            ValidOf(Request(StepFormat.STRUCTURED, Step(null, "Enter these") with { DataTable = [["a", null]] })).Edit.Steps[0].DataTable![0],
            Is.EqualTo(new[] { "a", string.Empty }));

    [Test]
    public void Should_RefuseAStepThatIsNotOnTheCase_When_ItsIdIsUnknown() =>
        Assert.That(
            ErrorsOf(Request(StepFormat.STRUCTURED, Step(null, "Open it", Guid.Parse("0193f000-0000-7000-8000-00000000ffff"))))["steps"],
            Is.EqualTo(new[] { "Step 1 refers to a step that is not on this case." }));
}

using Tcms.Http.Contract;
using Tcms.Repository.Cases;
using Tcms.Repository.Features;
using Tcms.Repository.UnitTests.Cases;

namespace Tcms.Repository.UnitTests.Features;

/// <summary>The import's rules that need no row: the bounds on the request, the hash a Background step is known by, and the bodies the case services are sent.</summary>
[TestFixture]
public sealed class ImportPlanningTests
{
    private static readonly Guid SuiteId = Guid.Parse("0193f000-0000-7000-8000-00000000f701");
    private static readonly Guid Kept = Guid.Parse("0193f000-0000-7000-8000-00000000f702");
    private static readonly Guid Other = Guid.Parse("0193f000-0000-7000-8000-00000000f703");

    private static FeatureFileBody File(string? path, string? content = "Feature: F\n") => new(path, content);

    private static IReadOnlyList<string> FilesErrors(params FeatureFileBody?[] files) =>
        ImportPlanning.ShapeErrors(files).GetValueOrDefault("files") ?? [];

    private static ParsedScenario Scenario(string? name = "S", string? objective = null, IReadOnlyList<string>? tags = null, IReadOnlyList<BackgroundStep>? background = null) =>
        new(name, 3, objective, tags ?? ["a", "b"], background ?? [], [new GherkinStep("GIVEN", "x", null, null, null, null)], "  Scenario: S", null);

    // ------------------------------------------------------------------ the bounds ----

    [Test]
    public void Should_FindNothingWrong_When_TheRequestIsWithinEveryBound()
    {
        Assert.That(ImportPlanning.ShapeErrors([File("a.feature"), File("b/c.feature")]), Is.Empty);
    }

    [Test]
    public void Should_AskForAFile_When_NoneWasSent()
    {
        Assert.That(FilesErrors(), Is.EqualTo(new[] { "Send at least one .feature file." }));
    }

    [Test]
    public void Should_RefuseMoreThanTwoHundredFiles_When_TheyAreAllSent()
    {
        var files = Enumerable.Range(0, ImportPlanning.MaxFiles + 1).Select(index => (FeatureFileBody?)File($"f{index}.feature")).ToArray();

        Assert.That(FilesErrors(files), Is.EqualTo(new[] { "Send at most 200 files in one request." }));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void Should_RefuseAFileWithNoPath_When_ThePathIsBlank(string? path)
    {
        Assert.That(FilesErrors(File(path)), Is.EqualTo(new[] { "Every file needs a path of 1 to 1024 characters." }));
    }

    [Test]
    public void Should_RefuseAMissingFileEntry_When_TheListHoldsNull()
    {
        Assert.That(FilesErrors((FeatureFileBody?)null), Is.EqualTo(new[] { "Every file needs a path of 1 to 1024 characters." }));
    }

    [Test]
    public void Should_RefuseAPathOverTheLimit_When_ItIsTooLong()
    {
        Assert.That(FilesErrors(File(new string('p', ImportPlanning.MaxPath + 1))), Is.EqualTo(new[] { "Every file needs a path of 1 to 1024 characters." }));
    }

    [Test]
    public void Should_NameTheSharedPath_When_TwoFilesHaveIt()
    {
        Assert.That(FilesErrors(File("a.feature"), File("a.feature")), Is.EqualTo(new[] { "Two files share the path 'a.feature'." }));
    }

    [Test]
    public void Should_NameTheFileOverOneMebibyte_When_ItsContentIsTooBig()
    {
        Assert.That(FilesErrors(File("big.feature", new string('x', ImportPlanning.MaxFileBytes + 1))), Is.EqualTo(new[] { "'big.feature' is larger than 1 MiB." }));
    }

    [Test]
    public void Should_MeasureBytesAndNotCharacters_When_TheContentIsMultiByte()
    {
        // 600 000 two-byte characters are under the limit counted as characters and over it counted as UTF-8.
        Assert.That(FilesErrors(File("wide.feature", new string('é', 600_000))), Is.EqualTo(new[] { "'wide.feature' is larger than 1 MiB." }));
    }

    [Test]
    public void Should_TreatNullContentAsEmpty_When_NothingWasSentForAFile()
    {
        Assert.That(FilesErrors(File("a.feature", null)), Is.Empty);
    }

    [Test]
    public void Should_RefuseTheTotal_When_EveryFileIsUnderTheLimitButTheSumIsNot()
    {
        var content = new string('x', ImportPlanning.MaxFileBytes);
        var files = Enumerable.Range(0, 9).Select(index => (FeatureFileBody?)File($"f{index}.feature", content)).ToArray();

        Assert.That(FilesErrors(files), Is.EqualTo(new[] { "The files total more than 8 MiB." }));
    }

    [Test]
    public void Should_ReportEachSentenceOnce_When_ManyFilesBreakTheSameRule()
    {
        var content = new string('x', ImportPlanning.MaxFileBytes + 1);

        Assert.That(FilesErrors(File("a.feature", content), File("b.feature", content)), Is.EqualTo(new[] { "'a.feature' is larger than 1 MiB.", "'b.feature' is larger than 1 MiB." }));
        Assert.That(FilesErrors(File(null), File(null)), Is.EqualTo(new[] { "Every file needs a path of 1 to 1024 characters." }));
    }

    // ------------------------------------------------------------------ the Background hash ----

    [Test]
    public void Should_HashToBgAndSixteenHexDigits_When_AStepIsKeyed()
    {
        var key = ImportPlanning.KeyOf(new BackgroundStep("Given a", ["Given a"]));

        Assert.That(key, Does.Match("^bg:[0-9a-f]{16}$"));
    }

    [Test]
    public void Should_HashIdentically_When_OnlyTheIndentationAndSpacingDiffer()
    {
        var plain = ImportPlanning.KeyOf(new BackgroundStep("Given a  step", ["Given a step", "  | a | b |"]));
        var reformatted = ImportPlanning.KeyOf(new BackgroundStep("Given a step", ["\tGiven   a\tstep  ", "| a | b |"]));

        Assert.That(reformatted, Is.EqualTo(plain));
    }

    [Test]
    public void Should_HashDifferently_When_TheBodyDiffers()
    {
        Assert.That(
            ImportPlanning.KeyOf(new BackgroundStep("Given a", ["Given a"])),
            Is.Not.EqualTo(ImportPlanning.KeyOf(new BackgroundStep("Given a", ["Given b"]))));
    }

    [Test]
    public void Should_KeepTheTitleWhole_When_ItFitsTheBudget()
    {
        var entry = ImportPlanning.EntryOf(new BackgroundStep(new string('t', 150), ["x"]));

        Assert.Multiple(() =>
        {
            Assert.That(entry.Title, Has.Length.EqualTo(150));
            Assert.That(entry.Truncated, Is.False);
        });
    }

    [Test]
    public void Should_CutTheTitleAt147AndAnEllipsis_When_ItIsOverTheBudget()
    {
        var entry = ImportPlanning.EntryOf(new BackgroundStep(new string('t', 151), ["x"]));

        Assert.Multiple(() =>
        {
            Assert.That(entry.Title, Is.EqualTo(new string('t', 147) + "…"));
            Assert.That(entry.Truncated, Is.True);
            Assert.That(entry.Body, Is.EqualTo(new[] { "x" }), "the body is the whole step: only the title is cut");
        });
    }

    [Test]
    public void Should_ListEachDistinctBackgroundOnceInTheOrderMet_When_FeaturesRepeatThem()
    {
        var first = new BackgroundStep("Given one", ["Given one"]);
        var second = new BackgroundStep("Given two", ["Given two"]);
        var features = new[]
        {
            new ParsedFeature("A", [Scenario("a1", background: [first, second]), Scenario("a2", background: [first])]),
            new ParsedFeature("B", [Scenario("b1", background: [second, new BackgroundStep("Given three", ["Given three"])])]),
        };

        var distinct = ImportPlanning.DistinctBackgrounds(features);

        Assert.That(distinct.Select(entry => entry.Entry.Title), Is.EqualTo(new[] { "Given one", "Given two", "Given three" }));
    }

    // ------------------------------------------------------------------ the steps an update keeps ----

    [Test]
    public void Should_KeepTheIdOfTheStoredStepWithTheSameWords_When_AnUpdateSendsIt()
    {
        var steps = new[] { new GherkinStep("GIVEN", "a payment", null, null, null, null), new GherkinStep("THEN", "new words", null, null, null, null) };

        var kept = ImportPlanning.KeepStepIds([(Kept, "GIVEN", "a payment"), (Other, "WHEN", "gone")], steps);

        Assert.That(kept.Select(step => step.Id), Is.EqualTo(new Guid?[] { Kept, null }));
    }

    [Test]
    public void Should_ClaimARepeatedStepsRowsInOrder_When_TheSameWordsAppearTwice()
    {
        var wait = new GherkinStep("AND", "I wait", null, null, null, null);

        var kept = ImportPlanning.KeepStepIds([(Kept, "AND", "I wait"), (Other, "AND", "I wait")], [wait, wait, wait]);

        Assert.That(kept.Select(step => step.Id), Is.EqualTo(new Guid?[] { Kept, Other, null }), "the second step binds to the second row, not the first one twice");
    }

    [Test]
    public void Should_CopyEveryStepMember_When_AStepIsSent()
    {
        var step = ImportPlanning.StepOf(
            new GherkinStep("WHEN", "act", "data", "expected", "doc", [["a", "b"], ["c", "d"]]), Kept);

        Assert.Multiple(() =>
        {
            Assert.That((step.Id, step.Keyword, step.Action, step.TestData, step.ExpectedResult, step.DocString), Is.EqualTo((Kept, "WHEN", "act", "data", "expected", "doc")));
            Assert.That(step.DataTable!.Select(row => row!.ToArray()).ToArray(), Is.EqualTo(new[] { new[] { "a", "b" }, new[] { "c", "d" } }));
        });
    }

    [Test]
    public void Should_SendNoTable_When_TheStepHasNone()
    {
        Assert.That(ImportPlanning.StepOf(new GherkinStep(null, "x", null, null, null, null)).DataTable, Is.Null);
    }

    // ------------------------------------------------------------------ the case body ----

    [Test]
    public void Should_WriteWhatTheFileStatesAndLeaveTheRest_When_ACaseBodyIsBuilt()
    {
        var request = ImportPlanning.CaseRequestOf(Scenario("Cancel", "why", ["x"]), "F#Cancel", SuiteId, Priority.HIGH, [Kept], [ImportPlanning.StepOf(new GherkinStep("GIVEN", "x", null, null, null, null))]);

        Assert.Multiple(() =>
        {
            Assert.That((request.Title, request.SuiteId, request.Objective, request.StepFormat, request.Priority), Is.EqualTo(("Cancel", SuiteId, "why", StepFormat.GHERKIN, Priority.HIGH)));
            Assert.That((request.AutomationStatus, request.AutomationKey, request.ChangeComment), Is.EqualTo((AutomationStatus.AUTOMATED, "F#Cancel", ImportPlanning.ChangeComment)));
            Assert.That(request.Tags, Is.EqualTo(new[] { "x" }));
            Assert.That(request.Preconditions!.Select(attachment => attachment!.ConditionId), Is.EqualTo(new Guid?[] { Kept }));
            Assert.That(new object?[] { request.Postconditions, request.ClassificationValueIds, request.DeclinedConditionIds, request.OwnerId }, Is.All.Null, "null is leave-alone: a human's answer survives every re-import");
        });
    }

    [Test]
    public void Should_ValidateAsACase_When_ABodyIsBuiltFromAScenario()
    {
        var request = ImportPlanning.CaseRequestOf(Scenario("Cancel"), "F#Cancel", null, Priority.MEDIUM, [], [ImportPlanning.StepOf(new GherkinStep("GIVEN", "x", null, null, null, null))]);

        Assert.That(CaseEditFixtures.ErrorsOf(request, CaseEditFixtures.Context()), Is.Empty);
    }

    // ------------------------------------------------------------------ the answer ----

    [Test]
    public void Should_CountEveryActionOnce_When_RowsAreTotalled()
    {
        ImportRow Row(ImportRowAction action) => new(action, null, null, null, 1, "p", [], null, null);

        var totals = ImportPlanning.Totals([Row(ImportRowAction.CREATE), Row(ImportRowAction.CREATE), Row(ImportRowAction.REFUSE), Row(ImportRowAction.SKIP), Row(ImportRowAction.UPDATE), Row(ImportRowAction.SKIP)]);

        Assert.That((totals.Create, totals.Refuse, totals.Skip, totals.Update), Is.EqualTo((2, 1, 2, 1)));
    }

    [Test]
    public void Should_TotalZeroes_When_ThereAreNoRows()
    {
        var totals = ImportPlanning.Totals([]);

        Assert.That((totals.Create, totals.Refuse, totals.Skip, totals.Update), Is.EqualTo((0, 0, 0, 0)));
    }

    [Test]
    public void Should_NameTheRefusedFields_When_TheCaseWriteWasInvalid()
    {
        var invalid = new CaseWrite.Invalid(new Dictionary<string, IReadOnlyList<string>> { ["title"] = ["Give it a title.", "Too long."], ["steps"] = ["No."] });

        Assert.That(ImportPlanning.WhyRefused(invalid), Is.EqualTo("refused: {title=[Give it a title., Too long.], steps=[No.]}"));
    }

    [Test]
    public void Should_SaySoPlainly_When_TheCaseWriteWasRefusedForAnyOtherReason()
    {
        Assert.That(ImportPlanning.WhyRefused(new CaseWrite.Stale()), Is.EqualTo("refused by the case write"));
    }
}

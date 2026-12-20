using Tcms.Http.Contract;
using Tcms.Repository.Cases;
using static Tcms.Repository.UnitTests.Cases.CaseEditFixtures;

namespace Tcms.Repository.UnitTests.Cases;

/// <summary>The non-step rules of <see cref="CaseEdit.Validate"/>: the four required fields, the suite, the automation pair, tags and the two refused fields.</summary>
[TestFixture]
public sealed class CaseEditFieldTests
{
    private static readonly Guid Other = Guid.Parse("0193f000-0000-7000-8000-00000000ce99");

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void Should_AskForATitle_When_ItIsBlankOrAbsent(string? title) =>
        Assert.That(ErrorsOf(Request() with { Title = title })["title"], Is.EqualTo(new[] { "Enter a title." }));

    [Test]
    public void Should_RefuseATitleOverThreeHundred_When_ItIsTooLong() =>
        Assert.That(ErrorsOf(Request() with { Title = new string('t', 301) })["title"], Is.EqualTo(new[] { "Keep the title under 300 characters." }));

    [Test]
    public void Should_AcceptATitleOfExactlyThreeHundred_When_ItIsAtTheCap() =>
        Assert.That(ErrorsOf(Request() with { Title = new string('t', 300) }), Is.Empty);

    [Test]
    public void Should_NameTheFourRequiredFieldsAtOnce_When_AllAreAbsent()
    {
        var errors = ErrorsOf(Request() with { Title = null, StepFormat = null, Priority = null, AutomationStatus = null });

        Assert.That(
            errors.Select(error => (error.Key, error.Value[0])),
            Is.EqualTo(new[]
            {
                ("title", "Enter a title."),
                ("stepFormat", "Choose a step format."),
                ("priority", "Choose a priority."),
                ("automationStatus", "Choose an automation status."),
            }));
    }

    [Test]
    public void Should_RefuseASuiteOfAnotherProject_When_ItIsNotLive() =>
        Assert.That(ErrorsOf(Request() with { SuiteId = Other })["suiteId"], Is.EqualTo(new[] { "That suite is not in this project." }));

    [Test]
    public void Should_UnfileTheCase_When_TheSuiteIdIsNull() =>
        Assert.That(ValidOf(Request() with { SuiteId = null }).Edit.SuiteId, Is.Null);

    [Test]
    public void Should_RefuseNotAutomatableWithNoReason_When_TheDatabaseCheckWouldAnswer500() =>
        Assert.That(
            ErrorsOf(Request() with { AutomationStatus = AutomationStatus.NOT_AUTOMATABLE })["notAutomatableReason"],
            Is.EqualTo(new[] { "Say why this case cannot be automated." }));

    [Test]
    public void Should_RefuseAutomatedWithNoKey_When_ResultsWouldHaveNothingToMatchOn() =>
        Assert.That(
            ErrorsOf(Request() with { AutomationStatus = AutomationStatus.AUTOMATED })["automationKey"],
            Is.EqualTo(new[] { "Give the automated test that covers this case, so results can be matched to it." }));

    [Test]
    public void Should_RefuseAKeyAnotherCaseHolds_When_TheKeyIsTaken()
    {
        var context = Context() with { TakenAutomationKeys = new HashSet<string> { "checkout.refund" } };

        Assert.That(
            ErrorsOf(Request() with { AutomationStatus = AutomationStatus.AUTOMATED, AutomationKey = " checkout.refund " }, context)["automationKey"],
            Is.EqualTo(new[] { "Another case in this company already reports under that key." }));
    }

    [Test]
    public void Should_ClearTheKey_When_TheStatusIsNotAutomated() =>
        Assert.That(ValidOf(Request() with { AutomationStatus = AutomationStatus.MANUAL, AutomationKey = "left.over" }).Edit.AutomationKey, Is.Null);

    [Test]
    public void Should_ClearTheReason_When_TheStatusIsNotNotAutomatable() =>
        Assert.That(ValidOf(Request() with { NotAutomatableReason = "left over" }).Edit.NotAutomatableReason, Is.Null);

    [Test]
    public void Should_KeepTheTrimmedKey_When_TheStatusIsAutomated() =>
        Assert.That(
            ValidOf(Request() with { AutomationStatus = AutomationStatus.AUTOMATED, AutomationKey = "  checkout.refund " }).Edit.AutomationKey,
            Is.EqualTo("checkout.refund"));

    [Test]
    public void Should_RefuseANegativeDuration_When_TheEstimateIsBelowZero() =>
        Assert.That(ErrorsOf(Request() with { EstimatedDurationSec = -1 })["estimatedDurationSec"], Is.EqualTo(new[] { "Enter a whole number of seconds." }));

    [Test]
    public void Should_StoreBlankOptionalTextAsNull_When_ItIsSentBlank()
    {
        var edit = ValidOf(Request() with { Description = "  ", Objective = string.Empty, ExpectedOutcome = " ", ChangeComment = "\t" }).Edit;

        Assert.That(
            new[] { edit.Description, edit.Objective, edit.ExpectedOutcome, edit.ChangeComment },
            Is.EqualTo(new string?[] { null, null, null, null }));
    }

    [Test]
    public void Should_TrimDeduplicateAndDropBlankTags_When_TheyAreSent() =>
        Assert.That(
            ValidOf(Request() with { Tags = [" smoke ", "smoke", "  ", null, "billing"] }).Tags,
            Is.EqualTo(new[] { "smoke", "billing" }));

    [Test]
    public void Should_LeaveTheTagsAlone_When_TheyAreAbsent() =>
        Assert.That(ValidOf(Request()).Tags, Is.Null);

    [Test]
    public void Should_ClearTheTags_When_TheListIsEmpty() =>
        Assert.That(ValidOf(Request() with { Tags = [] }).Tags, Is.Empty);

    [Test]
    public void Should_RefuseAnOverlongTag_When_ItWouldBeTruncated() =>
        Assert.That(ErrorsOf(Request() with { Tags = [new string('g', 61)] })["tags"], Is.EqualTo(new[] { "Keep each tag under 60 characters." }));

    [Test]
    public void Should_RefuseADifferentOwner_When_NoPathWritesThatColumn() =>
        Assert.That(ErrorsOf(Request() with { OwnerId = Other })["ownerId"], Is.EqualTo(new[] { "This field cannot be changed here yet." }));

    [Test]
    public void Should_AcceptTheStoredOwnerEchoed_When_ARoundTripSendsItBack() =>
        Assert.That(ErrorsOf(Request() with { OwnerId = Other }, Context() with { StoredOwnerId = Other }), Is.Empty);

    [Test]
    public void Should_RefuseANewAutomationTag_When_TheSetWouldChange() =>
        Assert.That(
            ErrorsOf(Request() with { AutomationTags = ["@smoke", "@nightly"] }, Context() with { StoredAutomationTags = ["@smoke"] })["automationTags"],
            Is.EqualTo(new[] { "This field cannot be changed here yet." }));

    [Test]
    public void Should_AcceptEchoedAutomationTagsInAnyOrder_When_TheyAreTheStoredSet() =>
        Assert.That(
            ErrorsOf(Request() with { AutomationTags = ["@regression", " @smoke ", "@smoke", ""] }, Context() with { StoredAutomationTags = ["@smoke", "@regression"] }),
            Is.Empty);
}

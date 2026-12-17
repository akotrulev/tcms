using Tcms.Http.Contract;
using Tcms.Repository.Conditions;

namespace Tcms.Repository.UnitTests.Conditions;

/// <summary>The one validator for a library entry's create and edit: every rule, every message, and every error reported at once.</summary>
[TestFixture]
public sealed class ConditionEditTests
{
    private static ConditionEdit.Outcome Validate(string? title = "Log in", string? type = "PRE", params string?[] body) =>
        ConditionEdit.Validate(new ConditionBody(title, type, body.Length == 0 ? ["Open the app"] : body));

    private static IReadOnlyDictionary<string, IReadOnlyList<string>> ErrorsOf(ConditionEdit.Outcome outcome) =>
        (outcome as ConditionEdit.Outcome.Invalid)?.Errors ?? throw new InvalidOperationException("The payload was expected to be refused.");

    private static ConditionEdit EditOf(ConditionEdit.Outcome outcome) =>
        (outcome as ConditionEdit.Outcome.Valid)?.Edit ?? throw new InvalidOperationException("The payload was expected to validate.");

    [Test]
    public void Should_Accept_When_TheTitleTheTypeAndABodyLineAreThere()
    {
        var edit = EditOf(Validate("Log in", "BOTH", "Open the app"));

        Assert.Multiple(() =>
        {
            Assert.That(edit.Title, Is.EqualTo("Log in"));
            Assert.That(edit.Type, Is.EqualTo(ConditionType.BOTH));
            Assert.That(edit.Body, Is.EqualTo(new[] { "Open the app" }));
        });
    }

    [Test]
    public void Should_TrimTheTitleAndDropBlankLinesKeepingTheOrder_When_TheBodyEndsInBlanks()
    {
        var edit = EditOf(Validate("  Trailing blanks  ", "PRE", "First", "   ", "Second", string.Empty, null));

        Assert.Multiple(() =>
        {
            Assert.That(edit.Title, Is.EqualTo("Trailing blanks"));
            Assert.That(edit.Body, Is.EqualTo(new[] { "First", "Second" }));
        });
    }

    [Test]
    public void Should_RefuseAnAllBlankBody_When_NobodyFilledTheFormIn()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ErrorsOf(Validate("T", "PRE", "  ", string.Empty))["body"], Is.EqualTo(new[] { "Add at least one action." }));
            Assert.That(ErrorsOf(ConditionEdit.Validate(new ConditionBody("T", "PRE", null)))["body"], Is.EqualTo(new[] { "Add at least one action." }));
        });
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void Should_AskForATitle_When_ItIsMissingOrBlank(string? title) =>
        Assert.That(ErrorsOf(Validate(title))["title"], Is.EqualTo(new[] { "Enter a title." }));

    [Test]
    public void Should_AcceptTheLongestTitleAndRefuseOneOver()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Validate(new string('t', ConditionEdit.MaxTitle)), Is.InstanceOf<ConditionEdit.Outcome.Valid>());
            Assert.That(ErrorsOf(Validate(new string('t', ConditionEdit.MaxTitle + 1)))["title"], Is.EqualTo(new[] { "Keep the title under 150 characters." }));
        });
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("pre")]
    [TestCase("EITHER")]
    public void Should_NotDefaultTheType_When_ItIsMissingOrNotAWireName(string? type) =>
        Assert.That(ErrorsOf(Validate(type: type))["type"], Is.EqualTo(new[] { "Choose whether this is a precondition, a postcondition, or both." }), "BOTH as a default would offer a forgotten field in both pickers");

    [TestCase("PRE", ConditionType.PRE)]
    [TestCase("POST", ConditionType.POST)]
    [TestCase("BOTH", ConditionType.BOTH)]
    public void Should_ReadEachWireName_When_TheTypeIsSent(string wire, ConditionType expected) =>
        Assert.That(EditOf(Validate(type: wire)).Type, Is.EqualTo(expected));

    [Test]
    public void Should_ReportEveryFieldAtOnceInTheOrderTheFormShowsThem_When_EverythingIsMissing()
    {
        var errors = ErrorsOf(ConditionEdit.Validate(new ConditionBody(null, null, null)));

        Assert.That(errors.Keys, Is.EqualTo(new[] { "title", "type", "body" }));
    }
}

namespace Tcms.Project.UnitTests;

/// <summary>The Java <c>ProjectEdit.validateCreate</c>: every field checked, every error reported, blanks read as absent.</summary>
[TestFixture]
public sealed class ProjectEditTests
{
    private static ProjectEdit.Outcome Validate(
        ProjectBody body, bool keyTaken = false, bool clientUnknown = false, bool firstManagerUnknown = false) =>
        ProjectEdit.ValidateCreate(body, keyTaken, clientUnknown, firstManagerUnknown);

    private static IReadOnlyDictionary<string, IReadOnlyList<string>> ErrorsOf(ProjectEdit.Outcome outcome) =>
        outcome is ProjectEdit.Outcome.Invalid invalid ? invalid.Errors : throw new AssertionException($"valid: {outcome}");

    [Test]
    public void Should_TrimEveryField_When_TheCreateIsValid()
    {
        var outcome = Validate(new ProjectBody("  OLB ", " Online Banking ", "  ", null, "project-3", null));

        Assert.That(outcome, Is.EqualTo(new ProjectEdit.Outcome.Valid(new ProjectEdit("OLB", "Online Banking", null, null, "project-3"))));
    }

    [TestCase(null, "Enter a project key.")]
    [TestCase("   ", "Enter a project key.")]
    [TestCase("olb", "Use 2–10 upper-case letters or digits, like OLB.")]
    [TestCase("A", "Use 2–10 upper-case letters or digits, like OLB.")]
    [TestCase("ELEVENCHARS", "Use 2–10 upper-case letters or digits, like OLB.")]
    [TestCase("PA-Y", "Use 2–10 upper-case letters or digits, like OLB.")]
    public void Should_FileOneKeyError_When_TheKeyIsMissingOrMalformed(string? key, string message)
    {
        var errors = ErrorsOf(Validate(new ProjectBody(key, "Name", null, null, null, null)));

        Assert.That(errors["key"], Is.EqualTo(new[] { message }));
    }

    [Test]
    public void Should_RefuseTheKeyWithTheTakenSentence_When_TheCompanyUsesIt()
    {
        var errors = ErrorsOf(Validate(new ProjectBody("OLB", "Name", null, null, null, null), keyTaken: true));

        Assert.That(errors["key"], Is.EqualTo(new[] { ProjectEdit.TakenKey }));
    }

    [Test]
    public void Should_NotCallTheKeyTaken_When_ItIsMalformedToo()
    {
        var errors = ErrorsOf(Validate(new ProjectBody("o", "Name", null, null, null, null), keyTaken: true));

        Assert.That(errors["key"], Has.Count.EqualTo(1).And.Not.Contain(ProjectEdit.TakenKey));
    }

    [Test]
    public void Should_FileEveryField_When_EveryFieldIsWrong()
    {
        var errors = ErrorsOf(Validate(
            new ProjectBody("bad key", " ", new string('d', ProjectEdit.MaxDescription + 1), TestIds.Next(), "#ff0000", null),
            clientUnknown: true));

        Assert.That(errors.Keys, Is.EqualTo(new[] { "key", "name", "description", "clientId", "color" }));
    }

    [Test]
    public void Should_RefuseTheName_When_ItIsOverTheCeiling()
    {
        var atCeiling = Validate(new ProjectBody("OK", new string('n', ProjectEdit.MaxName), null, null, null, null));
        var over = ErrorsOf(Validate(new ProjectBody("OK", new string('n', ProjectEdit.MaxName + 1), null, null, null, null)));

        Assert.Multiple(() =>
        {
            Assert.That(atCeiling, Is.InstanceOf<ProjectEdit.Outcome.Valid>(), "the ceiling is inclusive");
            Assert.That(over["name"], Is.EqualTo(new[] { "Keep the name under 200 characters." }));
        });
    }

    [Test]
    public void Should_IgnoreTheClientCheck_When_NoClientIsNamed()
    {
        var outcome = Validate(new ProjectBody("OK", "Name", null, null, null, null), clientUnknown: true);

        Assert.That(outcome, Is.InstanceOf<ProjectEdit.Outcome.Valid>());
    }

    [Test]
    public void Should_FileTheFirstManager_When_TheyAreNoMemberOfTheCompany()
    {
        var errors = ErrorsOf(Validate(new ProjectBody("OK", "Name", null, null, null, TestIds.Next()), firstManagerUnknown: true));

        Assert.That(errors["firstManagerId"], Is.EqualTo(new[] { "Choose a member of this company." }));
    }

    [Test]
    public void Should_IgnoreTheFirstManagerCheck_When_NobodyIsNamed()
    {
        var outcome = Validate(new ProjectBody("OK", "Name", null, null, null, null), firstManagerUnknown: true);

        Assert.That(outcome, Is.InstanceOf<ProjectEdit.Outcome.Valid>());
    }
}

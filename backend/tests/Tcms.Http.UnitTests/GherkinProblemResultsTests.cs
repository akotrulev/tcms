namespace Tcms.Http.UnitTests;

/// <summary>The Gherkin paste refusals (plan 025 D22) and the 400 that carries a title, a detail and field errors.</summary>
[TestFixture]
public sealed class GherkinProblemResultsTests
{
    [Test]
    public void Should_CarryTheCodeAsTypeAndThePositionAsLine_When_AGherkinRefusalIsBuilt()
    {
        var body = ProblemJson.Serialize(ProblemResults.Gherkin("gherkin-outline", "Scenario Outline is not supported yet", "Line 3: nope", 3).Problem);

        Assert.Multiple(() =>
        {
            Assert.That(body.GetProperty("status").GetInt32(), Is.EqualTo(400));
            Assert.That(body.GetProperty("type").GetString(), Is.EqualTo("gherkin-outline"));
            Assert.That(body.GetProperty("title").GetString(), Is.EqualTo("Scenario Outline is not supported yet"));
            Assert.That(body.GetProperty("line").GetInt32(), Is.EqualTo(3));
            Assert.That(body.GetProperty("errors").GetProperty("text")[0].GetString(), Is.EqualTo("Line 3: nope"));
        });
    }

    [Test]
    public void Should_LeaveTheLineOut_When_NoLineIsTheProblem()
    {
        var body = ProblemJson.Serialize(ProblemResults.Gherkin("gherkin-empty", "No steps found", "No steps found", null).Problem);

        Assert.That(ProblemJson.MemberNames(body), Does.Not.Contain("line"));
    }

    [Test]
    public void Should_AnswerAFourThirteenWithAStableType_When_ThePasteIsTooLarge()
    {
        var body = ProblemJson.Serialize(ProblemResults.PasteTooLarge().Problem);

        Assert.Multiple(() =>
        {
            Assert.That(body.GetProperty("status").GetInt32(), Is.EqualTo(413));
            Assert.That(body.GetProperty("type").GetString(), Is.EqualTo("payload-too-large"));
            Assert.That(ProblemJson.MemberNames(body), Does.Not.Contain("line"));
        });
    }

    [Test]
    public void Should_CarryTitleDetailAndFieldErrors_When_ABadRequestNamesFields()
    {
        var errors = new Dictionary<string, IReadOnlyList<string>> { ["mode"] = ["Send PREVIEW or APPLY."] };

        var body = ProblemJson.Serialize(ProblemResults.BadRequest("That request could not be read", "Send both mode and onExisting.", errors).Problem);

        Assert.Multiple(() =>
        {
            Assert.That(body.GetProperty("title").GetString(), Is.EqualTo("That request could not be read"));
            Assert.That(body.GetProperty("detail").GetString(), Is.EqualTo("Send both mode and onExisting."));
            Assert.That(body.GetProperty("errors").GetProperty("mode")[0].GetString(), Is.EqualTo("Send PREVIEW or APPLY."));
        });
    }
}

using Tcms.Execution.Mappings;
using Tcms.Execution.UnitTests.Runs;

namespace Tcms.Execution.UnitTests.Mappings;

[TestFixture]
public sealed class AutomationMappingEditTests
{
    [Test]
    public void Should_Accept_When_ANameAndALiveCaseAreSent()
    {
        var body = new AutomationMappingBody("  C#Name ", TestIds.Of(1));

        Assert.Multiple(() =>
        {
            Assert.That(AutomationMappingEdit.Refusals(body, liveCase: true), Is.Empty);
            Assert.That(AutomationMappingEdit.NameOf(body), Is.EqualTo("c#name"));
        });
    }

    [TestCase(null)]
    [TestCase("   ")]
    public void Should_AskForBoth_When_NeitherIsSent(string? name) =>
        Assert.That(
            AutomationMappingEdit.Refusals(new AutomationMappingBody(name, null), liveCase: false).Keys,
            Is.EqualTo(new[] { "testName", "caseId" }));

    [TestCase(500, 0)]
    [TestCase(501, 1)]
    public void Should_BoundTheName_When_ItIsStored(int length, int errors) =>
        Assert.That(
            AutomationMappingEdit.Refusals(new AutomationMappingBody(new string('a', length), TestIds.Of(1)), liveCase: true),
            Has.Count.EqualTo(errors));

    [Test]
    public void Should_RefuseTheCase_When_ItIsNotTheProjects() =>
        Assert.That(
            AutomationMappingEdit.Refusals(new AutomationMappingBody("a", TestIds.Of(1)), liveCase: false)["caseId"],
            Is.EqualTo(new[] { "That case is not one of this project's." }));
}

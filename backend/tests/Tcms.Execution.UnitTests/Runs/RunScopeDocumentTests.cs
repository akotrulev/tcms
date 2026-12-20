using Tcms.Execution.Runs;

namespace Tcms.Execution.UnitTests.Runs;

[TestFixture]
public sealed class RunScopeDocumentTests
{
    private static readonly Guid Plan = new("b0000000-0000-4000-8000-000000000001");
    private static readonly Guid Case = new("c0000000-0000-4000-8000-000000000001");
    private static readonly Guid Suite = new("d0000000-0000-4000-8000-000000000001");

    [Test]
    public void Should_ReadBackWhatWasAsked_When_TheRequestIsStored()
    {
        var stored = RunScopeDocument.Of(new RunWriteBody(
            "Smoke", Plan, null, null, null, null, null, null, [Case, Case, null], [Suite], [" a ", "a"], null, null));

        var read = RunScopeDocument.Read(stored)!;

        Assert.Multiple(() =>
        {
            Assert.That(read.PlanId, Is.EqualTo(Plan));
            Assert.That(read.CaseIds, Is.EqualTo(new[] { Case }));
            Assert.That(read.SuiteIds, Is.EqualTo(new[] { Suite }));
            Assert.That(read.Tags, Is.EqualTo(new[] { "a" }));
        });
    }

    [Test]
    public void Should_LeaveOutThePlan_When_NoneWasNamed() =>
        Assert.That(
            RunScopeDocument.Of(new RunWriteBody("Smoke", null, null, null, null, null, null, null, null, null, null, null, null)),
            Is.EqualTo("""{"caseIds":[],"suiteIds":[],"tags":[]}"""));

    [Test]
    public void Should_ServeEmptyArms_When_TheStoredDocumentNamesNone() =>
        Assert.That(RunScopeDocument.Read("{}")!.CaseIds, Is.Empty);

    [TestCase(null)]
    [TestCase("")]
    [TestCase("not json")]
    [TestCase("null")]
    public void Should_ReadAsUnrecorded_When_ThereIsNoReadableDocument(string? stored) =>
        Assert.That(RunScopeDocument.Read(stored), Is.Null);
}

using Tcms.Execution.Persistence;
using Tcms.Execution.Runs;

namespace Tcms.Execution.UnitTests.Runs;

/// <summary>A run made by hand carries the stack it was made for, which is what a release's case results match on.</summary>
[TestFixture]
public sealed class RunReleaseStackTests
{
    private static readonly Guid Case = TestIds.Of(1);

    private static RunEdit.Outcome Validate(string? releaseStack) =>
        RunEdit.Validate(
            new("PAY-12 cases", null, null, "2.4.0", releaseStack, null, null, null, [Case], null, null, null, null),
            planExists: false,
            new HashSet<Guid> { Case },
            new HashSet<Guid>(),
            [Case],
            assigneeExists: false,
            [Case]);

    [TestCase("Backend", "Backend")]
    [TestCase("  Backend  ", "Backend")]
    [TestCase("   ", null)]
    [TestCase(null, null)]
    public void Should_StoreTheTrimmedStackOnTheRun_When_ARunIsMade(string? sent, string? stored)
    {
        var edit = ((RunEdit.Outcome.Valid)Validate(sent)).Edit;

        var run = TestRun.Create(
            TestIds.Of(2), TestIds.Of(3), TestIds.Of(4), TestIds.Of(5), "TR-1", 1, edit, RunSource.Manual, null, TestIds.Of(6),
            null, new DateTimeOffset(2026, 3, 1, 12, 0, 0, TimeSpan.Zero));

        Assert.That(run.ReleaseStack, Is.EqualTo(stored));
    }

    [Test]
    public void Should_AcceptAStackName_When_ItIsAsLongAsAStacksCanBe() =>
        Assert.That(Validate(new string('s', 40)), Is.InstanceOf<RunEdit.Outcome.Valid>());

    [Test]
    public void Should_RefuseTheStack_When_ItsNameIsLongerThanAStacksCanBe() =>
        Assert.That(
            ((RunEdit.Outcome.Invalid)Validate(new string('s', 41))).Errors["releaseStack"],
            Is.EqualTo(new[] { "Keep the stack name under 40 characters." }));
}

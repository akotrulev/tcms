using Tcms.Http.Contract;

namespace Tcms.Execution.UnitTests.Runs;

[TestFixture]
public sealed class RunTallyTests
{
    [TestCase(StatusKind.PASSED, 1, 0, 0, 0, 0)]
    [TestCase(StatusKind.FAILED, 0, 1, 0, 0, 0)]
    [TestCase(StatusKind.BLOCKED, 0, 0, 1, 0, 0)]
    [TestCase(StatusKind.SKIPPED, 0, 0, 0, 1, 0)]
    [TestCase(StatusKind.UNTESTED, 0, 0, 0, 0, 1)]
    [TestCase(StatusKind.RETEST, 0, 0, 0, 0, 1)]
    [TestCase(StatusKind.WIP, 0, 0, 0, 0, 1)]
    public void Should_CountByKind_When_AStatusIsRecorded(
        StatusKind kind, int passed, int failed, int blocked, int skipped, int notRun)
    {
        var id = TestIds.Of(101);
        var statuses = new Dictionary<Guid, CaseStatus> { [id] = new CaseStatus("#000000", false, id, true, kind, "s") };

        var counts = ExecutionViews.Tally([(id, 1)], statuses);

        Assert.That(
            (counts.Passed, counts.Failed, counts.Blocked, counts.Skipped, counts.NotRun),
            Is.EqualTo((passed, failed, blocked, skipped, notRun)));
    }

    [Test]
    public void Should_OweAVerdictAndCountEveryRow_When_NoStatusResolves()
    {
        var counts = ExecutionViews.Tally([(null, 2), (TestIds.Of(102), 3)], new Dictionary<Guid, CaseStatus>());

        Assert.That((counts.NotRun, counts.Total), Is.EqualTo((5, 5)));
    }
}

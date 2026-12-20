using Tcms.Execution.Persistence;
using Tcms.Execution.Runs;
using Tcms.Http;

namespace Tcms.Execution.UnitTests.Runs;

/// <summary>The rows a run create and a status move write.</summary>
[TestFixture]
public sealed class RunRowChangesTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid Creator = new("a0000000-0000-4000-8000-000000000001");

    private static TestRun Run() =>
        TestRun.Create(
            TestIds.Of(101), TestIds.Of(102), TestIds.Of(103), TestIds.Of(104), "TR-1", 1,
            new RunEdit("Smoke", null, "4.10", null, null, null, null, null, []), "MANUAL", "{}", Creator, "key", Now);

    [Test]
    public void Should_StartNobodyAndDeriveTheSortKey_When_ARunIsCreated()
    {
        var run = Run();

        Assert.That(
            (run.Status, run.Source, run.StartedAt, run.CompletedAt, run.ReleaseSortKey),
            Is.EqualTo(("NOT_STARTED", "MANUAL", (DateTime?)null, (DateTime?)null, ReleaseSortKey.Of("4.10"))));
    }

    [TestCase("COMPLETED", true)]
    [TestCase("ABORTED", true)]
    [TestCase("IN_PROGRESS", false)]
    public void Should_CarryAnEndOnlyWhileClosed_When_TheStatusMoves(string target, bool ended)
    {
        var run = Run();
        run.ApplyStatus("ABORTED", Creator, Now);

        run.ApplyStatus(target, Creator, Now.AddHours(1));

        Assert.That(run.CompletedAt, Is.EqualTo(ended ? Now.AddHours(1).UtcDateTime : (DateTime?)null));
    }

    [Test]
    public void Should_PinTheVersionAndHoldNoResult_When_ACaseIsMaterialised()
    {
        var version = TestIds.Of(105);

        var execution = TestExecution.Materialise(
            TestIds.Of(106), TestIds.Of(107), TestIds.Of(108), TestIds.Of(109), TestIds.Of(110), version, null, "4.10", Now);

        Assert.That(
            (execution.CaseVersionId, execution.StatusId, execution.ExecutedAt, execution.ReleaseSortKey),
            Is.EqualTo((version, (Guid?)null, (DateTime?)null, ReleaseSortKey.Of("4.10"))));
    }
}

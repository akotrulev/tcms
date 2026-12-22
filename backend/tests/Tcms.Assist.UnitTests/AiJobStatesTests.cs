using Tcms.Assist.Persistence;
using Tcms.Http.Contract;
using AiJob = Tcms.Assist.Persistence.AiJob;
using static Tcms.Assist.UnitTests.AiJobBuilder;

namespace Tcms.Assist.UnitTests;

[TestFixture]
public sealed class AiJobStatesTests
{
    [TestCase(false, true, false, 0L, AiJobWaitingReason.NO_SERVER_AGENT)]
    [TestCase(true, false, true, 1_000L, AiJobWaitingReason.SERVER_AGENT_OFF)]
    [TestCase(true, true, true, 1_000L, AiJobWaitingReason.KEY_REFUSED)]
    [TestCase(true, true, false, 1_000L, AiJobWaitingReason.BUDGET_SPENT)]
    [TestCase(true, true, false, 999L, null)]
    public void Should_NameTheFirstThingHoldingTheServerAgent(
        bool configured, bool enabled, bool refused, long spent, AiJobWaitingReason? expected)
    {
        var agent = configured ? Agent(enabled) : null;
        if (refused)
        {
            agent?.RefuseKey("byo_key_rejected", Now.UtcDateTime, Now);
        }

        Assert.That(AiJobStates.HoldOf(agent, spent), Is.EqualTo(expected));
    }

    [TestCase(true, null, AiJobState.QUEUED, null)]
    [TestCase(true, AiJobWaitingReason.BUDGET_SPENT, AiJobState.WAITING, AiJobWaitingReason.BUDGET_SPENT)]
    [TestCase(false, null, AiJobState.WAITING, AiJobWaitingReason.NEEDS_A_PERSON)]
    [TestCase(false, AiJobWaitingReason.NO_SERVER_AGENT, AiJobState.WAITING, AiJobWaitingReason.NEEDS_A_PERSON)]
    public void Should_ReadAPendingJobByWhoCanRunIt(
        bool unattended, AiJobWaitingReason? hold, AiJobState state, AiJobWaitingReason? reason)
    {
        var shown = AiJobStates.Of(Pending(unattended), hold, Now);

        Assert.That(shown, Is.EqualTo((state, reason)));
    }

    [TestCase(1, 0, AiJobState.RUNNING)]
    [TestCase(1, 15, AiJobState.QUEUED)]
    [TestCase(3, 15, AiJobState.FAILED)]
    public void Should_ReadAnAbandonedRunAsWhatTheNextClaimMakesOfIt(int attempts, int minutes, AiJobState expected)
    {
        var job = Running(attempts);

        var (state, _) = AiJobStates.Of(job, null, Now.AddMinutes(minutes));

        Assert.That(state, Is.EqualTo(expected));
    }

    /// <summary>The list's SQL predicate and the rendered state are two readings of one rule.</summary>
    [Test]
    public void Should_FilterExactlyTheRowsThatReadTheState(
        [Values] AiJobState wanted,
        [Values(null, AiJobWaitingReason.SERVER_AGENT_OFF)] AiJobWaitingReason? hold,
        [Values(0, 15)] int minutes)
    {
        var done = Running();
        done.Succeed(null, Now);
        var failed = Running();
        failed.Fail(null, null, Now);
        var cancelled = Pending();
        cancelled.Cancel(Now);
        AiJob[] jobs = [Pending(), Pending(false), Running(), Running(3), done, failed, cancelled];
        var at = Now.AddMinutes(minutes);

        var filtered = jobs.Where(AiJobStates.Reading(wanted, hold, at).Compile());

        Assert.That(filtered, Is.EqualTo(jobs.Where(job => AiJobStates.Of(job, hold, at).State == wanted)));
    }

    [Test]
    public void Should_RefuseAStateThatIsNotShown()
    {
        Assert.That(() => AiJobStates.Reading((AiJobState)99, null, Now), Throws.TypeOf<ArgumentOutOfRangeException>());
    }
}

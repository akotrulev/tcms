using Tcms.Assist.Persistence;
using static Tcms.Assist.UnitTests.AiJobBuilder;

namespace Tcms.Assist.UnitTests;

[TestFixture]
public sealed class AiJobTests
{
    [TestCase(1, 1)]
    [TestCase(2, 5)]
    public void Should_WaitTheLaddersDelay_When_ARunIsToBeRetried(int attempts, int minutes)
    {
        var job = Running(attempts);

        job.Retry("byo_provider_error", null, Now);

        Assert.Multiple(() =>
        {
            Assert.That(job.Status, Is.EqualTo(AiJobStatus.Pending));
            Assert.That(job.NextAttemptAt, Is.EqualTo(Now.AddMinutes(minutes).UtcDateTime));
            Assert.That(job.LeaseUntil, Is.Null);
        });
    }

    [Test]
    public void Should_Fail_When_TheThirdRunIsToBeRetried()
    {
        var job = Running(3);

        job.Retry("byo_provider_error", null, Now);

        Assert.Multiple(() =>
        {
            Assert.That(job.Status, Is.EqualTo(AiJobStatus.Failed));
            Assert.That(job.ErrorCode, Is.EqualTo("byo_provider_error"));
            Assert.That(job.FinishedAt, Is.EqualTo(Now.UtcDateTime));
        });
    }

    [TestCase(1, AiJobStatus.Pending)]
    [TestCase(3, AiJobStatus.Failed)]
    public void Should_CountAnExpiredLeaseAsAnAttempt(int attempts, string status)
    {
        var job = Running(attempts);

        var abandoned = job.Abandon(Now + AiJobRules.Lease);

        Assert.Multiple(() =>
        {
            Assert.That(abandoned, Is.True);
            Assert.That(job.Status, Is.EqualTo(status));
            Assert.That(job.ErrorCode, Is.EqualTo("lease-expired"));
        });
    }

    [Test]
    public void Should_KeepTheRun_When_TheLeaseHasASecondLeft()
    {
        var job = Running();

        var abandoned = job.Abandon(Now + AiJobRules.Lease - TimeSpan.FromSeconds(1));

        Assert.Multiple(() =>
        {
            Assert.That(abandoned, Is.False);
            Assert.That(job.Status, Is.EqualTo(AiJobStatus.Running));
        });
    }

    [Test]
    public void Should_NotCountTheRun_When_TheKeyWasRefused()
    {
        var job = Running(2);

        job.ReturnForRefusedKey("byo_key_rejected", Now);

        Assert.Multiple(() =>
        {
            Assert.That(job.Status, Is.EqualTo(AiJobStatus.Pending));
            Assert.That(job.Attempts, Is.EqualTo(1));
            Assert.That(job.NextAttemptAt, Is.EqualTo(Now.UtcDateTime));
        });
    }

    [Test]
    public void Should_KeepTheServerAgentsSpendInItsMonth_When_APersonRunsTheJobNext()
    {
        var job = Running();
        job.Retry(null, null, Now);

        job.Claim(Id(9), null, null, Now.AddMonths(1));

        Assert.Multiple(() =>
        {
            Assert.That(job.Payer, Is.EqualTo(AiJobPayers.Person));
            Assert.That(job.ServerAgentTokensMonth, Is.EqualTo(new DateOnly(2026, 12, 1)));
        });
    }

    [Test]
    public void Should_CountInNoMonth_When_OnlyAPersonRanIt()
    {
        var job = Running(paidBy: Id(9));

        Assert.That(job.ServerAgentTokensMonth, Is.Null);
    }

    [TestCase("2026-12-31T23:59:59Z", "2026-12-01")]
    [TestCase("2027-01-01T00:00:00Z", "2027-01-01")]
    [TestCase("2027-01-01T01:00:00+02:00", "2026-12-01")]
    public void Should_CountByTheUtcMonth(string instant, string month)
    {
        var counted = AiJobRules.MonthOf(DateTimeOffset.Parse(instant, System.Globalization.CultureInfo.InvariantCulture));

        Assert.That(counted, Is.EqualTo(DateOnly.ParseExact(month, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)));
    }

    [Test]
    public void Should_StartTheAttemptsAgainAndKeepTheTokens_When_AFailedJobIsReopened()
    {
        var job = Running(3);
        job.Spend("anthropic", "claude-sonnet-5-5", 300, 90);
        job.Fail("run-limit", null, Now);

        var reopened = job.Reopen(Now);

        Assert.Multiple(() =>
        {
            Assert.That(reopened, Is.True);
            Assert.That(job.Status, Is.EqualTo(AiJobStatus.Pending));
            Assert.That(job.Attempts, Is.Zero);
            Assert.That(job.FinishedAt, Is.Null);
            Assert.That(job.InputTokens, Is.EqualTo(300));
        });
    }

    [Test]
    public void Should_RefuseToReopenOrCancel_When_TheStateDoesNotAllowIt()
    {
        var done = Running();
        done.Succeed(null, Now);

        Assert.Multiple(() =>
        {
            Assert.That(done.Reopen(Now), Is.False);
            Assert.That(done.Cancel(Now), Is.False);
            Assert.That(done.Status, Is.EqualTo(AiJobStatus.Done));
        });
    }

    [TestCase(0, true)]
    [TestCase(1, false)]
    public void Should_MarkTheKeyRefused_Only_When_NoSettingWasSavedSinceTheRunStarted(int savedMinutesAfter, bool marked)
    {
        var agent = Agent();
        agent.Change("anthropic", "claude-sonnet-5-5", null, true, 1_000, Id(5), Now.AddMinutes(savedMinutesAfter));

        var recorded = agent.RefuseKey("byo_key_rejected", Now.UtcDateTime, Now.AddMinutes(2));

        Assert.Multiple(() =>
        {
            Assert.That(recorded, Is.EqualTo(marked));
            Assert.That(agent.KeyRefusedAt is not null, Is.EqualTo(marked));
        });
    }
}

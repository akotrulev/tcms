using System.Globalization;
using Tcms.Execution.Runs;
using Tcms.Execution.Schedules;

namespace Tcms.Execution.UnitTests.Schedules;

/// <summary>The pure halves of <see cref="RunScheduleFiring"/>; the fire itself is the integration suite's.</summary>
[TestFixture]
public sealed class RunScheduleFiringRulesTests
{
    /// <summary>23:30 in Sofia on the 18th is still the 18th there and in UTC; 00:30 on the 19th is the 18th in UTC only.</summary>
    [TestCase("Europe/Sofia", "Nightly — 2026-12-19")]
    [TestCase("UTC", "Nightly — 2026-12-18")]
    [TestCase("Nowhere/AtAll", "Nightly — 2026-12-18")]
    public void Should_DateTheRunInTheSchedulesZone(string zoneId, string expected) =>
        Assert.That(RunScheduleFiring.NameFor("Nightly", Slot, zoneId), Is.EqualTo(expected));

    [Test]
    public void Should_CutTheNameAndKeepTheDate_When_TheScheduleNameIsAtTheCap()
    {
        var name = RunScheduleFiring.NameFor(new string('N', 200), Slot, "UTC");

        Assert.That(name, Is.EqualTo(new string('N', 187) + " — 2026-12-18"));
    }

    [Test]
    public void Should_NotSplitASurrogatePair_When_TheCutFallsInsideOne()
    {
        var name = RunScheduleFiring.NameFor(new string('N', 186) + "😀tail", Slot, "UTC");

        Assert.That(name, Is.EqualTo(new string('N', 186) + " — 2026-12-18"));
    }

    [Test]
    public void Should_RecordTheFirstFieldMessage_When_TheRunIsInvalid()
    {
        var errors = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            ["tags"] = ["nothing to execute"],
            ["planId"] = ["gone"],
        };

        Assert.That(NoRunOf(new RunWrite.Invalid(errors)).Message, Is.EqualTo("nothing to execute"));
    }

    [Test]
    public void Should_SaySo_When_AnInvalidRunGivesNoReason() =>
        Assert.That(
            NoRunOf(new RunWrite.Invalid(new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal))).Message,
            Is.EqualTo("The schedule produced no run, and gave no reason."));

    [Test]
    public void Should_RecordTheGatesSentence_When_TheApprovalGateRefuses() =>
        Assert.That(
            NoRunOf(new RunWrite.Gated("needs approved cases")),
            Is.EqualTo(new RunScheduleFiring.Attempt.NoRun("approval_gate", "needs approved cases")));

    [Test]
    public void Should_RecordTheRefusal_When_TheRunIsRefused() =>
        Assert.That(
            NoRunOf(new RunWrite.Refused("not now")),
            Is.EqualTo(new RunScheduleFiring.Attempt.NoRun("refused", "not now")));

    [Test]
    public void Should_RecordTheLostGrant_When_TheOwnerIsForbidden() =>
        Assert.That(NoRunOf(new RunWrite.Forbidden()).Message, Does.Contain("no longer has permission to create runs"));

    [Test]
    public void Should_RecordTheLostProject_When_TheOwnerCannotSeeIt() =>
        Assert.That(NoRunOf(new RunWrite.NotFound()).Message, Does.Contain("no longer visible to the schedule's owner"));

    private static readonly DateTimeOffset Slot = DateTimeOffset.Parse("2026-12-18T22:30:00Z", CultureInfo.InvariantCulture);

    private static RunScheduleFiring.Attempt.NoRun NoRunOf(RunWrite outcome) =>
        (RunScheduleFiring.Attempt.NoRun)RunScheduleFiring.AttemptOf(outcome);
}

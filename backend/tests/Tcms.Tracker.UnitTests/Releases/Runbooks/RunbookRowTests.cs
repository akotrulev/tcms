using Tcms.Http.Contract;
using Tcms.Tracker.Releases.Runbooks;
using RunbookRevisionRow = Tcms.Tracker.Persistence.RunbookRevision;
using RunbookTestRow = Tcms.Tracker.Persistence.RunbookTest;

namespace Tcms.Tracker.UnitTests.Releases.Runbooks;

/// <summary>Plan 045: what a runbook's rows keep and how a read shows them.</summary>
[TestFixture]
public sealed class RunbookRowTests
{
    private static readonly DateTimeOffset Saved = new(2026, 12, 23, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid Refund = new("01900000-0000-7000-8000-0000000000d1");
    private static readonly Guid Deleted = new("01900000-0000-7000-8000-0000000000d2");
    private static readonly UserRef Nora = new(null, "Nora", "nora@acme.test", new Guid("01900000-0000-7000-8000-0000000000b1"));

    private static readonly Dictionary<Guid, UserRef> Everyone = new() { [Nora.Id] = Nora };
    private static readonly Dictionary<Guid, string> Keys = new() { [Refund] = "PAY-1" };
    private static readonly HashSet<string> Cases = ["PAY-TC-1"];

    private static RunbookTestRow Test(bool retired) =>
        RunbookTestRow.Create(
            Guid.Empty, Guid.Empty, Guid.Empty, 3, Guid.Empty, stackId: null, everyRun: true, retired, Saved);

    private static RunbookRevisionRow Text(IReadOnlyList<StoredCarry> carries, bool byToken = false) =>
        RunbookRevisionRow.OfTest(
            Guid.Empty, Guid.Empty, Guid.Empty, Guid.Empty, "Late refund", "Day 31.", RevisionColumns.ToJson(carries),
            RevisionColumns.ToJson(["PAY-TC-1"]), Nora.Id, byToken, Saved);

    [TestCase(false, null)]
    [TestCase(true, "2026-12-23T09:00:00")]
    public void Should_SayWhenItWasRetired_When_ATestIsCreated(bool retired, string? when) =>
        Assert.That(Test(retired).RetiredAt?.ToString("s"), Is.EqualTo(when));

    [Test]
    public void Should_KeepWhenItWasRetired_When_ARetiredTestIsSavedAgain()
    {
        var test = Test(retired: true);

        test.Save(Guid.Empty, null, everyRun: false, retired: true, Saved.AddDays(1));

        Assert.That(test.RetiredAt, Is.EqualTo(Saved.UtcDateTime));
    }

    [Test]
    public void Should_RunAgain_When_ARetiredTestIsRestored()
    {
        var test = Test(retired: true);

        test.Save(Guid.Empty, null, everyRun: false, retired: false, Saved.AddDays(1));

        Assert.That(test.RetiredAt, Is.Null);
    }

    [Test]
    public void Should_ShowTheTestAsItsTextSaysIt_When_ItIsRead()
    {
        var shown = RunbookReader.TestView(
            Test(retired: true), Text([new StoredCarry(Refund, "fd8f3dcd8c2aaf51", "A line.")], byToken: true), Keys, Cases, Everyone,
            yourLastRun: null, lastOutcome: null);

        Assert.Multiple(() =>
        {
            Assert.That((shown.Key, shown.Title, shown.Body), Is.EqualTo(("T3", "Late refund", "Day 31.")));
            Assert.That((shown.EveryRun, shown.Retired, shown.ByAssistant), Is.EqualTo((true, true, true)));
            Assert.That(shown.Carries, Is.EqualTo(new[] { new CarriedCheck("fd8f3dcd8c2aaf51", "A line.", "PAY-1") }));
            Assert.That(shown.CaseKeys, Is.EqualTo(new[] { "PAY-TC-1" }));
            Assert.That((shown.WrittenBy, shown.WrittenAt), Is.EqualTo((Nora, Saved)));
        });
    }

    [Test]
    public void Should_LeaveOutTheCaseKey_When_ItsCaseIsGone() =>
        Assert.That(
            RunbookReader.TestView(
                Test(retired: false), Text([]), Keys, new HashSet<string>(), Everyone, yourLastRun: null, lastOutcome: null)
                .CaseKeys,
            Is.Empty);

    [TestCase(null, true, Description = "never ran the area")]
    [TestCase(-1, true, Description = "last ran it before the text was saved")]
    [TestCase(0, false)]
    [TestCase(1, false)]
    public void Should_SayTheTestChanged_When_ItWasSavedSinceTheCallerLastRan(int? minutesAfterTheSave, bool changed) =>
        Assert.That(
            RunbookReader.TestView(
                Test(retired: false), Text([]), Keys, Cases, Everyone,
                minutesAfterTheSave is { } minutes ? Saved.UtcDateTime.AddMinutes(minutes) : null, lastOutcome: null)
                .ChangedSinceYourRun,
            Is.EqualTo(changed));

    [TestCase(null, null)]
    [TestCase("FAILED", RunResultOutcome.FAILED)]
    public void Should_ShowTheLastResult_When_TheTestWasReported(string? stored, RunResultOutcome? shown) =>
        Assert.That(
            RunbookReader.TestView(Test(retired: false), Text([]), Keys, Cases, Everyone, yourLastRun: null, stored)
                .LastResult,
            Is.EqualTo(shown));

    [Test]
    public void Should_LeaveOutTheCarry_When_ItsIssueIsGone()
    {
        var carries = RunbookReader.CarriesOf(
            Text([new StoredCarry(Deleted, null, null), new StoredCarry(Refund, null, null)]), Keys);

        Assert.That(carries, Is.EqualTo(new[] { new CarriedCheck(null, null, "PAY-1") }));
    }

    [Test]
    public void Should_ShowTheNotesAndWhoWroteThem_When_TheyAreRead()
    {
        var notes = RunbookReader.NotesView(
            RunbookRevisionRow.OfNotes(Guid.Empty, Guid.Empty, Guid.Empty, "Use the sandbox.", Nora.Id, byToken: false, Saved),
            Everyone);

        Assert.That(
            (notes.Body, notes.ByAssistant, notes.WrittenBy, notes.WrittenAt),
            Is.EqualTo(("Use the sandbox.", false, Nora, Saved)));
    }

    [Test]
    public void Should_RefuseToRead_When_AColumnDoesNotHoldItsShape() =>
        Assert.Throws<InvalidOperationException>(() => RevisionColumns.Carries("{}"));
}

using Tcms.Http.Contract;
using Tcms.Tracker.Releases.Packs;
using ReleasePackEntryRow = Tcms.Tracker.Persistence.ReleasePackEntry;

namespace Tcms.Tracker.UnitTests.Releases.Packs;

/// <summary>Plan 045: an entry's "no screen shows it" mark, which a save that does not send it leaves as it was.</summary>
[TestFixture]
public sealed class PackEntryNoScreenTests
{
    private static readonly DateTimeOffset Written = new(2026, 12, 23, 9, 0, 0, TimeSpan.Zero);

    private static ReleasePackEntryRow Entry(bool? noScreen) =>
        ReleasePackEntryRow.Write(
            Guid.Empty, Guid.Empty, Guid.Empty, Guid.Empty, Guid.Empty, "Check the log.", "[]", evidenceOnly: false, noScreen,
            "v1", PackViews.Nora.Id, hold: false, Written);

    private static bool? Read(bool? sent)
    {
        var body = new PackEntryBody("Check the log.", [], false, sent, null, null);
        return PackRules.TryReadEntry(body, out var content, out _) ? content.NoScreen : null;
    }

    [TestCase(null, false)]
    [TestCase(false, false)]
    [TestCase(true, true)]
    public void Should_BeUnmarkedUnlessSaidOtherwise_When_AnEntryIsFirstWritten(bool? sent, bool stored) =>
        Assert.That(Entry(sent).NoScreen, Is.EqualTo(stored));

    [TestCase(true, null, true)]
    [TestCase(false, null, false)]
    [TestCase(true, false, false)]
    [TestCase(false, true, true)]
    public void Should_KeepTheMarkUnlessSent_When_AnEntryIsRewritten(bool before, bool? sent, bool stored)
    {
        var entry = Entry(before);

        entry.Rewrite("Check the log again.", "[]", evidenceOnly: false, sent, "v2", PackViews.Nora.Id, hold: true, Written);

        Assert.That(entry.NoScreen, Is.EqualTo(stored));
    }

    [TestCase(null)]
    [TestCase(false)]
    [TestCase(true)]
    public void Should_PassOnWhatWasSent_When_AnEntryIsRead(bool? sent) => Assert.That(Read(sent), Is.EqualTo(sent));

    [TestCase(false)]
    [TestCase(true)]
    public void Should_ShowTheStoredMark_When_AnEntryGoesOnTheWire(bool marked)
    {
        var read = PackReader.EntryOf(
            Entry(marked), Written.UtcDateTime, IssueTestState.TO_TEST, "v1",
            new Dictionary<Guid, UserRef> { [PackViews.Nora.Id] = PackViews.Nora });

        Assert.That(read.NoScreen, Is.EqualTo(marked));
    }
}

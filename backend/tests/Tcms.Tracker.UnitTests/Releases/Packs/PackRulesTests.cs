using Tcms.Http.Contract;
using Tcms.Tracker.Releases.Packs;

namespace Tcms.Tracker.UnitTests.Releases.Packs;

/// <summary>Plan 044 §2: the writer table, what a release state allows, the input limits and the flags a read shows.</summary>
[TestFixture]
public sealed class PackRulesTests
{
    private static readonly DateTime Entered = new(2026, 12, 20, 9, 0, 0, DateTimeKind.Utc);

    // byPerson, held, redraft asked, stored lockVersion, sent lockVersion
    [TestCase(true, false, false, null, null, nameof(EntryDecision.SaveHeld))]
    [TestCase(true, false, false, 2L, 2L, nameof(EntryDecision.SaveHeld))]
    [TestCase(true, true, false, 2L, 2L, nameof(EntryDecision.SaveHeld))]
    [TestCase(true, true, true, 2L, 2L, nameof(EntryDecision.SaveHeld))]
    [TestCase(true, false, false, 2L, null, nameof(EntryDecision.Changed))]
    [TestCase(true, true, false, 2L, 1L, nameof(EntryDecision.Changed))]
    [TestCase(true, false, false, null, 0L, nameof(EntryDecision.Changed))]
    [TestCase(false, false, false, null, null, nameof(EntryDecision.SaveDrafted))]
    [TestCase(false, false, false, 2L, null, nameof(EntryDecision.SaveDrafted))]
    [TestCase(false, false, false, 2L, 2L, nameof(EntryDecision.SaveDrafted))]
    [TestCase(false, false, true, 2L, null, nameof(EntryDecision.SaveDrafted))]
    [TestCase(false, true, true, 2L, null, nameof(EntryDecision.SaveDrafted))]
    [TestCase(false, true, false, 2L, null, nameof(EntryDecision.Held))]
    [TestCase(false, true, false, 2L, 2L, nameof(EntryDecision.Held))]
    [TestCase(false, true, false, 2L, 1L, nameof(EntryDecision.Held))]
    [TestCase(false, true, true, 2L, 1L, nameof(EntryDecision.Changed))]
    [TestCase(false, false, false, 2L, 1L, nameof(EntryDecision.Changed))]
    [TestCase(false, false, false, null, 0L, nameof(EntryDecision.Changed))]
    public void Should_DecideAsTheWriterTable_When_AnEntryIsSaved(
        bool byPerson, bool held, bool redraft, long? stored, long? sent, string decision) =>
        Assert.That(PackRules.Decide(byPerson, held, redraft, stored, sent).ToString(), Is.EqualTo(decision));

    [TestCase(ReleaseStatus.OPEN, "notcut")]
    [TestCase(ReleaseStatus.CUT, null)]
    [TestCase(ReleaseStatus.CLOSED, null)]
    public void Should_ReadOnlyACutOrClosedRelease_When_ASheetIsAskedFor(ReleaseStatus status, string? refused) =>
        Assert.That(PackRules.ReadRefusal(status)?.Name, Is.EqualTo(refused));

    [TestCase(ReleaseStatus.OPEN, "notcut")]
    [TestCase(ReleaseStatus.CUT, null)]
    [TestCase(ReleaseStatus.CLOSED, "frozen")]
    public void Should_WriteOnlyACutRelease_When_ASheetIsSaved(ReleaseStatus status, string? refused) =>
        Assert.That(PackRules.WriteRefusal(status, "2.4.0")?.Name, Is.EqualTo(refused));

    [TestCase(false, false, true)]
    [TestCase(true, false, false)]
    [TestCase(true, true, true)]
    public void Should_AskForWriting_When_TheEntryIsMissingOrMarked(bool hasEntry, bool redraft, bool write) =>
        Assert.That(PackRules.ShouldWrite(hasEntry, redraft), Is.EqualTo(write));

    [TestCase(IssueTestState.TO_TEST, false)]
    [TestCase(IssueTestState.PASSED, false)]
    [TestCase(IssueTestState.NOT_TESTED, false)]
    [TestCase(IssueTestState.FAILED, true)]
    [TestCase(IssueTestState.RETEST, true)]
    public void Should_ShowTheFailedVerdict_When_TheIssueIsFailedOrReadyToReTest(IssueTestState state, bool shown) =>
        Assert.That(PackRules.FailedOf(state, PackViews.Verdict()) is not null, Is.EqualTo(shown));

    [TestCase(IssueTestState.RETEST, -1, true)]
    [TestCase(IssueTestState.RETEST, 0, false)]
    [TestCase(IssueTestState.RETEST, 1, false)]
    [TestCase(IssueTestState.FAILED, -1, false)]
    public void Should_SayWrittenBeforeTheFix_When_AnIssueToReTestEnteredItsStatusAfterTheEntry(
        IssueTestState state, int writtenMinutesAfter, bool before) =>
        Assert.That(PackRules.BeforeFix(state, Entered.AddMinutes(writtenMinutesAfter), Entered), Is.EqualTo(before));

    [TestCase(false, false, false)]
    [TestCase(true, false, true)]
    [TestCase(false, true, true)]
    public void Should_CountATasksMark_When_AnIssueIsMustTest(bool own, bool task, bool mustTest) =>
        Assert.That(PackRules.MustTest(PackViews.Listed(mustTest: own, taskMustTest: task)), Is.EqualTo(mustTest));

    [TestCase(new[] { "evidence", "evidence" }, true)]
    [TestCase(new[] { "evidence", "run" }, false)]
    [TestCase(new[] { "evidence", "none" }, false)]
    [TestCase(new string[0], false)]
    public void Should_CloseByEvidence_When_EveryIssueHasAnEvidenceOnlyEntry(string[] entries, bool closed) =>
        Assert.That(
            PackRules.ClosedByEvidence(entries
                .Select(entry => PackViews.Issue(entry == "none" ? null : PackViews.Entry(evidenceOnly: entry == "evidence")))
                .ToList()),
            Is.EqualTo(closed));

    [TestCase(IssueDocLinkTargetKind.DOC_BLOCK, null, true)]
    [TestCase(IssueDocLinkTargetKind.EXTERNAL_URL, "https://example.test/a", true)]
    [TestCase(IssueDocLinkTargetKind.EXTERNAL_GIT, null, false)]
    public void Should_NameALink_When_ItIsAProductPageOrAnAddress(IssueDocLinkTargetKind kind, string? url, bool named) =>
        Assert.That(PackRules.IsNamedInMaterial(kind, url), Is.EqualTo(named));

    [TestCase(null, null)]
    [TestCase("abc", "abc")]
    [TestCase("abcde", "abcd")]
    [TestCase("abc\U0001F600", "abc", Description = "never half of a surrogate pair")]
    public void Should_CutAtTheLimit_When_TheTextIsLonger(string? text, string? cut) =>
        Assert.That(PackRules.Cut(text, 4), Is.EqualTo(cut));
}

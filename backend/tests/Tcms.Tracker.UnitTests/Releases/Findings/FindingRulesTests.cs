using Tcms.Http.Contract;
using Tcms.Tenancy;
using Tcms.Tracker.Persistence;
using Tcms.Tracker.Releases.Findings;

namespace Tcms.Tracker.UnitTests.Releases.Findings;

/// <summary>Plan 046: when a finding is complete, who writes it and when, and the shape of what they send.</summary>
[TestFixture]
public sealed class FindingRulesTests
{
    private static readonly Guid Starter = new("01900000-0000-7000-8000-0000000000a1");
    private static readonly Guid Another = new("01900000-0000-7000-8000-0000000000a2");
    private static readonly Guid Draft = new("01900000-0000-7000-8000-0000000000e1");
    private static readonly DateTimeOffset Now = new(2026, 12, 23, 9, 0, 0, TimeSpan.Zero);

    private static ApiTokenPrincipal Token => new(default, default, default, default, null, "API");

    private static FindingContent Report(
        FindingKind kind = FindingKind.BUG,
        string? steps = "1. Refund.",
        string? expected = "A second approver.",
        string? decidedBy = "FI-12 criterion 1",
        string? actual = "Sent at once.",
        string? environment = "stage",
        string? build = "2.4.0+318",
        string? account = "tester.anna",
        string? noFileReason = "Seen on screen.") =>
        new(
            "Refund asks no approver", kind, null, steps, expected, decidedBy, actual, environment, build, account,
            noFileReason, null, null, false, null, null, []);

    private static ReleaseFinding Finding(FindingContent report)
    {
        var finding = ReleaseFinding.Record(
            Draft, Draft, Draft, Draft, Draft, 1, Starter, byToken: false, idempotencyKey: null, Now);
        finding.Write(report, null, null);
        return finding;
    }

    private static FindingReportBody Body(
        string? title = "Refund asks no approver",
        FindingKind? kind = FindingKind.BUG,
        string? steps = null,
        IReadOnlyList<Guid>? drafts = null,
        Guid? runId = null,
        int? rowVersion = null,
        bool? stillFails = null,
        string? foundInKey = null) =>
        new(
            title, kind, null, steps, null, null, null, null, null, null, null, foundInKey, null, stillFails, null, null,
            drafts, runId, rowVersion);

    private static IEnumerable<string>? RefusedOf(FindingReportBody? body, bool replacing = false)
    {
        FindingRules.TryReadReport(
            body, replacing ? FindingWrite.Replace : FindingWrite.Record, out _, out var refused);
        return refused?.Keys;
    }

    [Test]
    public void Should_MissNothing_When_EveryPartIsThere() =>
        Assert.That(FindingRules.Missing(Finding(Report()), hasFile: false), Is.Empty);

    [Test]
    public void Should_NameEveryPartInThePlansOrder_When_ABugHasOnlyItsTitle() =>
        Assert.That(
            FindingRules.Missing(
                Finding(Report(FindingKind.BUG, null, null, null, null, null, null, null, null)), hasFile: false),
            Is.EqualTo(new[]
            {
                FindingMissing.STEPS, FindingMissing.ACTUAL, FindingMissing.ENVIRONMENT, FindingMissing.BUILD,
                FindingMissing.ACCOUNT, FindingMissing.EVIDENCE, FindingMissing.EXPECTED, FindingMissing.DECIDED_BY,
            }));

    [Test]
    public void Should_AskNoExpectedOrDeciding_When_ItIsAQuestion() =>
        Assert.That(
            FindingRules.Missing(Finding(Report(FindingKind.QUESTION, expected: null, decidedBy: null)), hasFile: false),
            Is.Empty);

    [Test]
    public void Should_CountAFileAsEvidence_When_ThereIsNoReason() =>
        Assert.That(FindingRules.Missing(Finding(Report(noFileReason: null)), hasFile: true), Is.Empty);

    [Test]
    public void Should_NameEvidence_When_ThereIsNeitherFileNorReason() =>
        Assert.That(
            FindingRules.Missing(Finding(Report(noFileReason: " ")), hasFile: false),
            Is.EqualTo(new[] { FindingMissing.EVIDENCE }));

    [TestCase(ReleaseStatus.CUT, true, true, true)]
    [TestCase(ReleaseStatus.CLOSED, true, true, false)]
    [TestCase(ReleaseStatus.CUT, false, true, false)]
    [TestCase(ReleaseStatus.CUT, true, false, false)]
    public void Should_OfferStillFails_When_ACountedBugIsInAReleaseThatIsNotClosed(
        ReleaseStatus release, bool counted, bool isDefect, bool offered) =>
        Assert.That(FindingRules.IsReturnable(release, counted, isDefect), Is.EqualTo(offered));

    [Test]
    public void Should_RefuseANewFindingAsNotCut_When_TheReleaseIsOpen() =>
        Assert.That(FindingRules.RecordRefusal(ReleaseStatus.OPEN, "2.4.0"), Is.TypeOf<FindingAnswer.NotCut>());

    [Test]
    public void Should_RefuseANewFindingNamingTheRelease_When_ItIsClosed() =>
        Assert.That(
            (FindingRules.RecordRefusal(ReleaseStatus.CLOSED, "2.4.0") as FindingAnswer.Frozen)?.Detail,
            Does.Contain("2.4.0"));

    [Test]
    public void Should_TakeANewFinding_When_TheReleaseIsCut() =>
        Assert.That(FindingRules.RecordRefusal(ReleaseStatus.CUT, "2.4.0"), Is.Null);

    [Test]
    public void Should_LetAPersonWrite_When_SomebodyElseStartedTheRun() =>
        Assert.That(FindingRules.MayWriteOnRun(null, Another, Starter), Is.True);

    [Test]
    public void Should_LetATokenWrite_When_ItsPersonStartedTheRun() =>
        Assert.That(FindingRules.MayWriteOnRun(Token, Starter, Starter), Is.True);

    [Test]
    public void Should_KeepATokenOut_When_SomebodyElseStartedTheRun() =>
        Assert.That(FindingRules.MayWriteOnRun(Token, Another, Starter), Is.False);

    [Test]
    public void Should_TakeAChange_When_TheFindingIsOpenAndTheVersionIsCurrent() =>
        Assert.That(FindingRules.OpenRefusal(nameof(FindingStatus.OPEN), 2, 2), Is.Null);

    [Test]
    public void Should_RefuseAsChanged_When_TheVersionIsNotCurrent() =>
        Assert.That(FindingRules.OpenRefusal(nameof(FindingStatus.OPEN), 2, 1), Is.TypeOf<FindingAnswer.Changed>());

    [TestCase(FindingStatus.LOGGED)]
    [TestCase(FindingStatus.CLOSED)]
    public void Should_RefuseAsNotOpenBeforeTheVersion_When_TheFindingIsDecided(FindingStatus status) =>
        Assert.That(FindingRules.OpenRefusal(status.ToString(), 2, 1), Is.TypeOf<FindingAnswer.NotOpen>());

    [Test]
    public void Should_RefuseATokenAsNotItsRun_When_SomebodyElseStartedIt() =>
        Assert.That(
            FindingRules.WriterRefusal("BUG", FindingKind.BUG, Token, Another, Starter),
            Is.TypeOf<FindingAnswer.NotYourRun>());

    [Test]
    public void Should_AskForAPerson_When_ATokenChangesTheKind() =>
        Assert.That(
            FindingRules.WriterRefusal("BUG", FindingKind.QUESTION, Token, Starter, Starter),
            Is.TypeOf<FindingAnswer.PersonRequired>());

    [Test]
    public void Should_LetATokenReplace_When_TheKindStaysAndTheRunIsItsPersons() =>
        Assert.That(FindingRules.WriterRefusal("BUG", FindingKind.BUG, Token, Starter, Starter), Is.Null);

    [Test]
    public void Should_LetAPersonChangeTheKind_When_SomebodyElseStartedTheRun() =>
        Assert.That(FindingRules.WriterRefusal("BUG", FindingKind.QUESTION, null, Another, Starter), Is.Null);

    [TestCase(FindingKind.QUESTION, FindingKind.BUG, true)]
    [TestCase(FindingKind.QUESTION, FindingKind.QUESTION, false)]
    [TestCase(FindingKind.BUG, FindingKind.BUG, false)]
    [TestCase(FindingKind.BUG, FindingKind.QUESTION, false)]
    public void Should_CallItARuling_When_AQuestionBecomesABug(FindingKind held, FindingKind sent, bool ruling) =>
        Assert.That(FindingRules.IsRuling(held.ToString(), sent), Is.EqualTo(ruling));

    [Test]
    public void Should_NameWhatARulingLacks_When_ItSaysNeither() =>
        Assert.That(
            FindingRules.RulingRefusal(Report(expected: null, decidedBy: null))?.Keys,
            Is.EqualTo(new[] { "expected", "decidedBy" }));

    [Test]
    public void Should_TakeARuling_When_ItSaysWhatAndWhy() =>
        Assert.That(FindingRules.RulingRefusal(Report()), Is.Null);

    [Test]
    public void Should_SayTheRulingAndItsSource_When_ItIsCommented() =>
        Assert.That(
            FindingRules.RulingComment(3, "Backend", "2.4.0", Report()),
            Is.EqualTo(
                "Finding 3 of Backend 2.4.0 ruled a bug.\n\nA second approver.\n\nSource: FI-12 criterion 1"));

    [Test]
    public void Should_KeepTheFiles_When_TheFindingIsLogged() =>
        Assert.That(
            FindingRules.RemovalRefusal(nameof(FindingStatus.LOGGED), ReleaseStatus.CLOSED, "2.4.0", mayRemove: true),
            Is.TypeOf<FindingAnswer.Logged>());

    [Test]
    public void Should_KeepTheFiles_When_TheReleaseIsClosed() =>
        Assert.That(
            FindingRules.RemovalRefusal(nameof(FindingStatus.OPEN), ReleaseStatus.CLOSED, "2.4.0", mayRemove: true),
            Is.TypeOf<FindingAnswer.Frozen>());

    [Test]
    public void Should_RefuseSomebodyElsesFile_When_TheCallerMayNotRemoveIt() =>
        Assert.That(
            FindingRules.RemovalRefusal(nameof(FindingStatus.OPEN), ReleaseStatus.CUT, "2.4.0", mayRemove: false),
            Is.TypeOf<FindingAnswer.NotYourFile>());

    [Test]
    public void Should_RemoveTheFile_When_TheFindingIsClosedInACutRelease() =>
        Assert.That(
            FindingRules.RemovalRefusal(nameof(FindingStatus.CLOSED), ReleaseStatus.CUT, "2.4.0", mayRemove: true),
            Is.Null);

    [Test]
    public void Should_NameTitleKindAndRun_When_ARecordingSendsNoBody() =>
        Assert.That(RefusedOf(null), Is.EqualTo(new[] { "title", "kind", "runId" }));

    [Test]
    public void Should_AskForTheRowVersion_When_AReplacementSendsNone() =>
        Assert.That(RefusedOf(Body(), replacing: true), Is.EqualTo(new[] { "rowVersion" }));

    [Test]
    public void Should_RefuseTheRowVersion_When_ItIsZero() =>
        Assert.That(RefusedOf(Body(rowVersion: 0), replacing: true), Is.EqualTo(new[] { "rowVersion" }));

    [Test]
    public void Should_AcceptTheTitle_When_ItIs200Characters() =>
        Assert.That(RefusedOf(Body(title: new string('t', 200), runId: Draft)), Is.Null);

    [Test]
    public void Should_RefuseTheTitle_When_ItIs201Characters() =>
        Assert.That(RefusedOf(Body(title: new string('t', 201), runId: Draft)), Is.EqualTo(new[] { "title" }));

    [Test]
    public void Should_RefuseTheSteps_When_TheyPassTheirLimit() =>
        Assert.That(RefusedOf(Body(steps: new string('s', 10_001), runId: Draft)), Is.EqualTo(new[] { "steps" }));

    [Test]
    public void Should_RefuseTheDrafts_When_ThereAreMoreThan20() =>
        Assert.That(
            RefusedOf(Body(drafts: Enumerable.Range(1, 21).Select(Numbered).ToList(), runId: Draft)),
            Is.EqualTo(new[] { "draftIds" }));

    [Test]
    public void Should_CountADraftOnce_When_ItIsSentTwice()
    {
        FindingRules.TryReadReport(
            Body(drafts: [Draft, Draft], runId: Draft), FindingWrite.Record, out var report, out _);

        Assert.That(report?.DraftIds, Is.EqualTo(new[] { Draft }));
    }

    [Test]
    public void Should_TrimTextsAndDropEmptyOnes_When_TheReportIsRead()
    {
        FindingRules.TryReadReport(
            Body(title: "  A title  ", steps: " \n ", foundInKey: " FI-1 ", runId: Draft), FindingWrite.Record,
            out var report, out _);

        Assert.That(
            (report?.Title, report?.Steps, report?.FoundInKey, report?.StillFails),
            Is.EqualTo(("A title", (string?)null, "FI-1", false)));
    }

    [Test]
    public void Should_FillEnvironmentAndBuild_When_TheReportLeavesThemOut()
    {
        var filled = FindingRules.FromRun(Report(environment: null, build: null), "uat", "7");

        Assert.That((filled.Environment, filled.Build), Is.EqualTo(("uat", "7")));
    }

    [Test]
    public void Should_KeepItsOwnEnvironmentAndBuild_When_TheReportNamesThem()
    {
        var kept = FindingRules.FromRun(Report(), "uat", "7");

        Assert.That((kept.Environment, kept.Build), Is.EqualTo(("stage", "2.4.0+318")));
    }

    [Test]
    public void Should_TrimTheNote_When_ItIsRead()
    {
        FindingRules.TryReadNote(new FindingNoteBody("  seen again ", null), out var note, out _);

        Assert.That(note, Is.EqualTo("seen again"));
    }

    [TestCase(null)]
    [TestCase("   ")]
    public void Should_RefuseTheNote_When_ItSaysNothing(string? body) =>
        Assert.That(FindingRules.TryReadNote(new FindingNoteBody(body, null), out _, out _), Is.False);

    [Test]
    public void Should_RefuseTheNoteOnItsBody_When_ItPassesItsLimit()
    {
        FindingRules.TryReadNote(new FindingNoteBody(new string('n', 10_001), null), out _, out var refused);

        Assert.That(refused?.Keys, Is.EqualTo(new[] { "body" }));
    }

    private static Guid Numbered(int number) => new($"01900000-0000-7000-8000-{number:D12}");
}

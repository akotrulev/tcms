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

    private static FindingLogBody Logged(
        FindingOutcome? outcome = FindingOutcome.NEW_BUG,
        int? rowVersion = 1,
        string? title = null,
        FindingLogChecked? surface = null,
        string? issueKey = null) =>
        new(rowVersion, outcome, title, null, null, null, surface, null, issueKey);

    private static FindingClosureBody Closed(
        FindingCloseReason? reason = FindingCloseReason.NOT_A_BUG,
        int? rowVersion = 1,
        string? note = "By design.",
        Guid? duplicateOfId = null) =>
        new(rowVersion, reason, note, duplicateOfId);

    private static IEnumerable<string>? LogRefused(FindingLogBody? body)
    {
        FindingRules.TryReadLog(body, out _, out var refused);
        return refused?.Keys;
    }

    private static IEnumerable<string>? CloseRefused(FindingClosureBody? body)
    {
        FindingRules.TryReadClosure(body, out _, out var refused);
        return refused?.Keys;
    }

    private static string? NameOf(FindingAnswer? answer) => answer?.Name;

    [TestCase("LOGGED", 1, "QUESTION", true, "notopen")]
    [TestCase("CLOSED", 2, "BUG", false, "notopen")]
    [TestCase("OPEN", 2, "QUESTION", true, "changed")]
    [TestCase("OPEN", 1, "QUESTION", true, "question")]
    [TestCase("OPEN", 1, "BUG", true, "incomplete")]
    [TestCase("OPEN", 1, "BUG", false, null)]
    public void Should_RefuseInThePlansOrder_When_AFindingIsLogged(
        string status, int read, string kind, bool lacking, string? refusal) =>
        Assert.That(
            NameOf(FindingRules.LogRefusal(status, 1, read, kind, lacking ? [FindingMissing.ACCOUNT] : [])),
            Is.EqualTo(refusal));

    [Test]
    public void Should_NameEveryMissingPart_When_TheReportIsIncomplete()
    {
        var refused = (FindingAnswer.Incomplete?)FindingRules.LogRefusal(
            "OPEN", 1, 1, "BUG",
            FindingRules.Missing(
                Finding(Report(FindingKind.BUG, null, null, null, null, null, null, null, null)), hasFile: false));

        Assert.That(
            refused?.Detail,
            Is.EqualTo(
                "The report is not complete. Still missing: the steps, what happened, the environment, the build, the "
                + "account, a file, or why there is none, the expected result, what decided the expected result."));
    }

    [TestCase(ReleaseStatus.CLOSED, false, "frozen")]
    [TestCase(ReleaseStatus.CUT, false, "notreturnable")]
    [TestCase(ReleaseStatus.CUT, true, null)]
    public void Should_ReturnOnlyACountedBugOfACutRelease_When_ItStillFails(
        ReleaseStatus release, bool returnable, string? refusal) =>
        Assert.That(NameOf(FindingRules.ReturnRefusal(release, "2.4.0", returnable)), Is.EqualTo(refusal));

    [TestCase(IssueLevel.EPIC, IssueStatusKind.NOT_STARTED, "issuenotopen")]
    [TestCase(IssueLevel.STORY, IssueStatusKind.DONE, "issuenotopen")]
    [TestCase(IssueLevel.STORY, IssueStatusKind.NOT_STARTED, null)]
    [TestCase(IssueLevel.TASK, IssueStatusKind.IN_PROGRESS, null)]
    public void Should_AddOnlyToAnOpenIssueThatIsNoEpic_When_ItIsAlreadyKnown(
        IssueLevel level, IssueStatusKind status, string? refusal) =>
        Assert.That(NameOf(FindingRules.ExistingRefusal(level, status)), Is.EqualTo(refusal));

    [TestCase("CLOSED", null, false, 1, null)]
    [TestCase("LOGGED", "EXISTING", true, 1, null)]
    [TestCase("LOGGED", "NEW_BUG", false, 1, null)]
    [TestCase("LOGGED", "RETURNED", false, 1, null)]
    [TestCase("LOGGED", "NEW_BUG", true, 1, "notopen")]
    [TestCase("LOGGED", "RETURNED", true, 1, "notopen")]
    [TestCase("OPEN", null, false, 2, "notopen")]
    [TestCase("CLOSED", null, false, 2, "changed")]
    public void Should_ReopenOnlyWhatMayBeReopened_When_Asked(
        string status, string? outcome, bool issueLive, int read, string? refusal) =>
        Assert.That(
            NameOf(FindingRules.ReopenRefusal(status, outcome, issueLive, 1, read)), Is.EqualTo(refusal));

    [Test]
    public void Should_BeATarget_When_ItIsAnotherFindingThatIsNoDuplicate() =>
        Assert.That(FindingRules.IsDuplicateTarget(Another, Finding(Report())), Is.True);

    [Test]
    public void Should_BeNoTarget_When_ItIsTheFindingItself() =>
        Assert.That(FindingRules.IsDuplicateTarget(Draft, Finding(Report())), Is.False);

    [Test]
    public void Should_BeNoTarget_When_ThereIsNone() =>
        Assert.That(FindingRules.IsDuplicateTarget(Another, null), Is.False);

    [Test]
    public void Should_BeNoTarget_When_ItIsClosedAsADuplicate()
    {
        var target = Finding(Report());
        target.Close(FindingCloseReason.DUPLICATE, null, Starter, Starter, Now);

        Assert.That(FindingRules.IsDuplicateTarget(Another, target), Is.False);
    }

    [TestCase("QUESTION", FindingCloseReason.NOT_A_BUG, true)]
    [TestCase("BUG", FindingCloseReason.NOT_A_BUG, false)]
    [TestCase("QUESTION", FindingCloseReason.CANNOT_REPRODUCE, false)]
    public void Should_TellTheIssue_When_AQuestionIsRuledNotABug(string kind, FindingCloseReason reason, bool told) =>
        Assert.That(FindingRules.IsNotABugRuling(kind, reason), Is.EqualTo(told));

    [Test]
    public void Should_SayItWasRuledNotABugAndWhy_When_AQuestionIsClosed() =>
        Assert.That(
            FindingRules.NotABugComment(2, "Backend", "2.4.0", "Intended."),
            Is.EqualTo("Finding 2 of Backend 2.4.0 ruled not a bug.\n\nIntended."));

    [Test]
    public void Should_SayItWasSeenAgainAboveTheReport_When_ItIsAlreadyKnown() =>
        Assert.That(
            FindingRules.SeenAgainComment(1, "Backend", "2.4.0", "The report."),
            Is.EqualTo("Seen again by testing in Backend 2.4.0 (finding 1).\n\nThe report."));

    [Test]
    public void Should_NameTheFindingAndWhatHappened_When_ItReturnsAnIssue() =>
        Assert.That(
            FindingRules.ReturnNote(4, "Total is wrong", "It reads 45.00."),
            Is.EqualTo("Finding 4: Total is wrong\n\nIt reads 45.00."));

    [Test]
    public void Should_RefuseTheVersionAndOutcome_When_ALogHasNoBody() =>
        Assert.That(LogRefused(null), Is.EquivalentTo(new[] { "rowVersion", "outcome" }));

    [Test]
    public void Should_RefuseTheVersion_When_ALogSendsZero() =>
        Assert.That(LogRefused(Logged(rowVersion: 0)), Is.EqualTo(new[] { "rowVersion" }));

    [Test]
    public void Should_RefuseTheTitle_When_ItIsTooLong() =>
        Assert.That(LogRefused(Logged(title: new string('a', 201))), Is.EqualTo(new[] { "title" }));

    [TestCase(FindingOutcome.RETURNED, null, null, "checked")]
    [TestCase(FindingOutcome.NEW_BUG, FindingLogChecked.SCREEN, null, "checked")]
    [TestCase(FindingOutcome.EXISTING, null, null, "issueKey")]
    [TestCase(FindingOutcome.EXISTING, null, "  ", "issueKey")]
    [TestCase(FindingOutcome.NEW_BUG, null, "FI-21", "issueKey")]
    public void Should_RefuseAMemberTheOutcomeDoesNotTake_When_Logged(
        FindingOutcome outcome, FindingLogChecked? surface, string? issueKey, string field) =>
        Assert.That(
            LogRefused(Logged(outcome, surface: surface, issueKey: issueKey)), Is.EqualTo(new[] { field }));

    [Test]
    public void Should_CarryTheSurfaceOfAVerdict_When_ItStillFails()
    {
        FindingRules.TryReadLog(
            Logged(FindingOutcome.RETURNED, surface: FindingLogChecked.API_ONLY), out var logging, out _);

        Assert.That(logging?.Checked, Is.EqualTo(CheckedSurface.API_ONLY));
    }

    [Test]
    public void Should_TrimTheKeyAndDropABlankTitle_When_AlreadyKnown()
    {
        FindingRules.TryReadLog(
            Logged(FindingOutcome.EXISTING, title: " ", issueKey: " FI-21 "), out var logging, out _);

        Assert.That((logging?.Title, logging?.IssueKey, logging?.Checked), Is.EqualTo(((string?)null, "FI-21", (CheckedSurface?)null)));
    }

    [Test]
    public void Should_RefuseTheVersionAndReason_When_ACloseHasNoBody() =>
        Assert.That(CloseRefused(null), Is.EquivalentTo(new[] { "rowVersion", "reason" }));

    [Test]
    public void Should_RefuseTheVersion_When_ACloseSendsZero() =>
        Assert.That(CloseRefused(Closed(rowVersion: 0)), Is.EqualTo(new[] { "rowVersion" }));

    [TestCase(FindingCloseReason.NOT_A_BUG, null)]
    [TestCase(FindingCloseReason.CANNOT_REPRODUCE, "   ")]
    public void Should_AskWhy_When_AFindingIsClosedWithNoNote(FindingCloseReason reason, string? note) =>
        Assert.That(CloseRefused(Closed(reason, note: note)), Is.EqualTo(new[] { "note" }));

    [Test]
    public void Should_RefuseTheNote_When_ItIsTooLong() =>
        Assert.That(CloseRefused(Closed(note: new string('a', 2001))), Is.EqualTo(new[] { "note" }));

    [Test]
    public void Should_AskWhichFinding_When_ADuplicateNamesNone() =>
        Assert.That(
            CloseRefused(Closed(FindingCloseReason.DUPLICATE, note: null)), Is.EqualTo(new[] { "duplicateOfId" }));

    [Test]
    public void Should_RefuseAFinding_When_TheReasonIsNotDuplicate() =>
        Assert.That(CloseRefused(Closed(duplicateOfId: Another)), Is.EqualTo(new[] { "duplicateOfId" }));

    [Test]
    public void Should_NeedNoNote_When_ADuplicateNamesItsFinding()
    {
        FindingRules.TryReadClosure(
            Closed(FindingCloseReason.DUPLICATE, note: null, duplicateOfId: Another), out var closing, out _);

        Assert.That(closing, Is.EqualTo(new FindingClosing(1, FindingCloseReason.DUPLICATE, null, Another)));
    }
}

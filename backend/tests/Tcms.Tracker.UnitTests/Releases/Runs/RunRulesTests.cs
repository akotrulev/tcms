using Tcms.Http.Contract;
using Tcms.Tenancy;
using Tcms.Tracker.Releases.Runs;

namespace Tcms.Tracker.UnitTests.Releases.Runs;

/// <summary>Plan 045: who runs a runbook, when, and the shape of what they send.</summary>
[TestFixture]
public sealed class RunRulesTests
{
    private static readonly Guid Stack = new("01900000-0000-7000-8000-0000000000a1");
    private static readonly Guid OtherStack = new("01900000-0000-7000-8000-0000000000a2");
    private static readonly Guid Draft = new("01900000-0000-7000-8000-0000000000e1");

    private static ApiTokenPrincipal Token(string purpose) => new(default, default, default, default, null, purpose);

    private static RunStartBody Start(
        int? part = 1, string? build = "4f2a1c9", string? environment = "staging", string? assistant = null) =>
        new(null, part, build, environment, assistant);

    private static RunResultBody Result(
        RunResultOutcome? outcome = RunResultOutcome.PASSED,
        RunSurface? surface = RunSurface.SCREEN,
        string? observed = "Saw it.",
        IReadOnlyList<Guid>? drafts = null) =>
        new(outcome, surface, observed, drafts);

    private static IEnumerable<string>? RefusedOf(RunStartBody? body)
    {
        RunRules.TryReadStart(body, out _, out var refused);
        return refused?.Keys;
    }

    private static IEnumerable<string>? RefusedOf(RunResultBody? body)
    {
        RunRules.TryReadResult(body, out _, out var refused);
        return refused?.Keys;
    }

    [Test]
    public void Should_LetASignedInPersonTest_When_NoTokenAsks() => Assert.That(RunRules.IsTester(null), Is.True);

    [TestCase("API", true)]
    [TestCase("IN_APP_ASSISTANT", false)]
    [TestCase("SERVER_AGENT", false)]
    public void Should_LetOnlyAPersonsOwnTokenTest_When_ATokenAsks(string purpose, bool tests) =>
        Assert.That(RunRules.IsTester(Token(purpose)), Is.EqualTo(tests));

    [Test]
    public void Should_RefuseAsNotCut_When_TheReleaseIsOpen() =>
        Assert.That(RunRules.StateRefusal(ReleaseStatus.OPEN, "2.4.0"), Is.TypeOf<RunbookRunOutcome.NotCut>());

    [Test]
    public void Should_RefuseAsFrozenNamingTheRelease_When_ItIsClosed() =>
        Assert.That(
            (RunRules.StateRefusal(ReleaseStatus.CLOSED, "2.4.0") as RunbookRunOutcome.Frozen)?.Detail,
            Does.Contain("2.4.0"));

    [Test]
    public void Should_RefuseNothing_When_TheReleaseIsCut() =>
        Assert.That(RunRules.StateRefusal(ReleaseStatus.CUT, "2.4.0"), Is.Null);

    [TestCase(false, ReleaseStatus.CLOSED, RunbookRunStatus.ABANDONED, typeof(RunbookRunOutcome.NotStarter))]
    [TestCase(true, ReleaseStatus.CLOSED, RunbookRunStatus.ABANDONED, typeof(RunbookRunOutcome.Frozen))]
    [TestCase(true, ReleaseStatus.OPEN, RunbookRunStatus.RUNNING, typeof(RunbookRunOutcome.NotCut))]
    [TestCase(true, ReleaseStatus.CUT, RunbookRunStatus.ABANDONED, typeof(RunbookRunOutcome.RunFinished))]
    [TestCase(true, ReleaseStatus.CUT, RunbookRunStatus.FINISHED, typeof(RunbookRunOutcome.RunFinished))]
    public void Should_JudgeTheStarterThenTheReleaseThenTheRun_When_AResultIsRefused(
        bool starter, ReleaseStatus release, RunbookRunStatus run, Type refusal) =>
        Assert.That(RunRules.ReportRefusal(starter, release, "2.4.0", run), Is.TypeOf(refusal));

    [Test]
    public void Should_TakeTheResult_When_TheStarterReportsToARunningRunOfACutRelease() =>
        Assert.That(RunRules.ReportRefusal(true, ReleaseStatus.CUT, "2.4.0", RunbookRunStatus.RUNNING), Is.Null);

    [Test]
    public void Should_RunATest_When_ItIsLiveAndForEveryStackOrTheReleases()
    {
        Assert.Multiple(() =>
        {
            Assert.That(RunRules.RunsFor(null, null, Stack), Is.True);
            Assert.That(RunRules.RunsFor(null, Stack, Stack), Is.True);
            Assert.That(RunRules.RunsFor(null, OtherStack, Stack), Is.False);
            Assert.That(RunRules.RunsFor(DateTime.UnixEpoch, null, Stack), Is.False);
        });
    }

    [Test]
    public void Should_TrimTheTexts_When_AStartIsRead()
    {
        RunRules.TryReadStart(Start(2, " 4f2a1c9 ", " staging ", " Claude Code "), out var content, out _);

        Assert.That(content, Is.EqualTo(new RunStartContent(null, 2, "4f2a1c9", "staging", "Claude Code")));
    }

    [TestCase(null)]
    [TestCase("  ")]
    public void Should_NameNoAssistant_When_NoneIsSent(string? sent)
    {
        RunRules.TryReadStart(Start(assistant: sent), out var content, out _);

        Assert.That(content!.Assistant, Is.Null);
    }

    private static IEnumerable<TestCaseData> RefusedStarts()
    {
        yield return new TestCaseData(Start(part: null), "part").SetArgDisplayNames("no part");
        yield return new TestCaseData(Start(part: 0), "part").SetArgDisplayNames("part 0");
        yield return new TestCaseData(Start(build: null), "build").SetArgDisplayNames("no build");
        yield return new TestCaseData(Start(build: "  "), "build").SetArgDisplayNames("blank build");
        yield return new TestCaseData(Start(build: new string('b', 101)), "build").SetArgDisplayNames("long build");
        yield return new TestCaseData(Start(environment: null), "environment").SetArgDisplayNames("no environment");
        yield return new TestCaseData(Start(environment: new string('e', 61)), "environment")
            .SetArgDisplayNames("long environment");
        yield return new TestCaseData(Start(assistant: new string('a', 101)), "assistant")
            .SetArgDisplayNames("long assistant");
    }

    [TestCaseSource(nameof(RefusedStarts))]
    public void Should_NameTheOneFieldAtFault_When_AStartIsMalformed(object body, string field) =>
        Assert.That(RefusedOf((RunStartBody)body), Is.EqualTo(new[] { field }));

    [Test]
    public void Should_AcceptAStart_When_EveryTextIsAtItsLimit() =>
        Assert.That(
            RefusedOf(Start(1, new string('b', 100), new string('e', 60), new string('a', 100))), Is.Null);

    [Test]
    public void Should_NameEveryMissingMember_When_NoStartIsSent() =>
        Assert.That(RefusedOf((RunStartBody?)null), Is.EqualTo(new[] { "part", "build", "environment" }));

    private static IEnumerable<TestCaseData> RefusedResults()
    {
        yield return new TestCaseData(Result(outcome: null), "outcome").SetArgDisplayNames("no outcome");
        yield return new TestCaseData(Result(surface: null), "checked").SetArgDisplayNames("passed, nothing checked");
        yield return new TestCaseData(Result(RunResultOutcome.FAILED, null), "checked")
            .SetArgDisplayNames("failed, nothing checked");
        yield return new TestCaseData(Result(RunResultOutcome.NOT_RUN), "checked").SetArgDisplayNames("not run, checked");
        yield return new TestCaseData(Result(observed: null), "observed").SetArgDisplayNames("nothing observed");
        yield return new TestCaseData(Result(RunResultOutcome.NOT_RUN, null, " "), "observed")
            .SetArgDisplayNames("not run, no why");
        yield return new TestCaseData(Result(observed: new string('o', 4001)), "observed")
            .SetArgDisplayNames("long observed");
        yield return new TestCaseData(
                Result(drafts: Enumerable.Range(0, 11).Select(_ => new Guid(_, 0, 0, new byte[8])).ToList()), "draftIds")
            .SetArgDisplayNames("11 files");
    }

    [TestCaseSource(nameof(RefusedResults))]
    public void Should_NameTheOneFieldAtFault_When_AResultIsMalformed(object body, string field) =>
        Assert.That(RefusedOf((RunResultBody)body), Is.EqualTo(new[] { field }));

    [TestCase(RunResultOutcome.PASSED, RunSurface.API_ONLY)]
    [TestCase(RunResultOutcome.FAILED, RunSurface.SCREEN)]
    [TestCase(RunResultOutcome.NOT_RUN, null)]
    public void Should_AcceptAResult_When_WhatWasCheckedFitsTheOutcome(RunResultOutcome outcome, RunSurface? surface) =>
        Assert.That(RefusedOf(Result(outcome, surface, new string('o', 4000))), Is.Null);

    [Test]
    public void Should_CountADraftOnce_When_ItIsSentTwice()
    {
        RunRules.TryReadResult(Result(observed: " Saw it. ", drafts: [Draft, Draft]), out var content, out _);

        Assert.That((content!.Observed, content.DraftIds.Single()), Is.EqualTo(("Saw it.", Draft)));
    }

    [Test]
    public void Should_NameEveryMissingMember_When_NoResultIsSent() =>
        Assert.That(RefusedOf((RunResultBody?)null), Is.EqualTo(new[] { "outcome", "observed" }));
}

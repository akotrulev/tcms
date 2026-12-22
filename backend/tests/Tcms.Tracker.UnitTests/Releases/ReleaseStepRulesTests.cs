using Tcms.Http.Contract;
using Tcms.Tracker.Issues;
using Tcms.Tracker.Releases;
using Tcms.Tracker.UnitTests.Issues;
using IssueRow = Tcms.Tracker.Persistence.Issue;
using ReleaseRow = Tcms.Tracker.Persistence.Release;

namespace Tcms.Tracker.UnitTests.Releases;

/// <summary>Plan 043 §2: what a step takes, the order it refuses in, what a close carries and the needs it asks about.</summary>
[TestFixture]
public sealed class ReleaseStepRulesTests
{
    private const string Version = "2.4.0";

    private static readonly Guid Backend = new("00000000-0000-7000-8000-000000000001");
    private static readonly Guid Frontend = new("00000000-0000-7000-8000-000000000002");

    private static ReleaseStepBody Body(params ReleaseStepRefBody?[] also) => new(["ACME-1"], null, also);

    private static IEnumerable<string>? RefusedFields(ReleaseStepBody? body) =>
        ReleaseStepRules.TryReadChoices(Backend, body, out _, out var refused) ? null : refused.Keys;

    private static IssueForTesting Tested(string key, IssueTestState state) => new(Guid.Empty, key, 1, state, MustTest: false);

    private static Type? Kind(StepRefusal? refusal) => refusal?.GetType();

    [Test]
    public void Should_TakeThePathsReleaseThenTheNamedOnes_When_AlsoNamesAnother()
    {
        ReleaseStepRules.TryReadChoices(Backend, Body(new ReleaseStepRefBody(Frontend, [])), out var choices, out _);

        Assert.That(choices?.Select(choice => choice.ReleaseId), Is.EqualTo(new[] { Backend, Frontend }));
    }

    [Test]
    public void Should_NameTheUnpassedKeys_When_NoBodyIsSent() =>
        Assert.That(RefusedFields(null), Is.EqualTo(new[] { "unpassedKeys" }));

    [Test]
    public void Should_NameTheUnpassedKeys_When_TheListIsMissing() =>
        Assert.That(RefusedFields(new ReleaseStepBody(null)), Is.EqualTo(new[] { "unpassedKeys" }));

    [Test]
    public void Should_NameTheEntry_When_ItIsNull() =>
        Assert.That(RefusedFields(Body([null])), Is.EqualTo(new[] { "also[0].releaseId" }));

    [Test]
    public void Should_NameTheEntry_When_ItNamesNoRelease() =>
        Assert.That(RefusedFields(Body(new ReleaseStepRefBody(null, []))), Is.EqualTo(new[] { "also[0].releaseId" }));

    [Test]
    public void Should_NameTheEntry_When_ItNamesThePathsRelease() =>
        Assert.That(RefusedFields(Body(new ReleaseStepRefBody(Backend, []))), Is.EqualTo(new[] { "also[0].releaseId" }));

    [Test]
    public void Should_NameTheSecondEntry_When_AReleaseIsNamedTwice() =>
        Assert.That(
            RefusedFields(Body(new ReleaseStepRefBody(Frontend, []), new ReleaseStepRefBody(Frontend, []))),
            Is.EqualTo(new[] { "also[1].releaseId" }));

    [Test]
    public void Should_NameTheEntrysKeys_When_TheyAreMissing() =>
        Assert.That(
            RefusedFields(Body(new ReleaseStepRefBody(Frontend, null))), Is.EqualTo(new[] { "also[0].unpassedKeys" }));

    [TestCase(ReleaseStatus.OPEN, false, typeof(StepRefusal.NotCut))]
    [TestCase(ReleaseStatus.CLOSED, true, typeof(StepRefusal.Frozen))]
    [TestCase(ReleaseStatus.CUT, true, typeof(StepRefusal.AlreadyInProduction))]
    [TestCase(ReleaseStatus.CUT, false, null)]
    public void Should_MarkOnlyACutReleaseNotYetInProduction(ReleaseStatus status, bool inProduction, Type? refusal) =>
        Assert.That(Kind(ReleaseStepRules.MarkRefusal(status, Version, inProduction)), Is.EqualTo(refusal));

    [TestCase(ReleaseStatus.OPEN, false, typeof(StepRefusal.NotCut))]
    [TestCase(ReleaseStatus.CLOSED, true, typeof(StepRefusal.Frozen))]
    [TestCase(ReleaseStatus.CUT, false, typeof(StepRefusal.NotInProduction))]
    [TestCase(ReleaseStatus.CUT, true, null)]
    public void Should_TakeASmokeTestOrAnUndo_Only_InProduction(ReleaseStatus status, bool inProduction, Type? refusal) =>
        Assert.That(Kind(ReleaseStepRules.InProductionRefusal(status, Version, inProduction)), Is.EqualTo(refusal));

    [TestCase(ReleaseStatus.OPEN, false, null, true, typeof(StepRefusal.NotCut))]
    [TestCase(ReleaseStatus.CLOSED, true, null, true, typeof(StepRefusal.Frozen))]
    [TestCase(ReleaseStatus.CUT, false, null, true, typeof(StepRefusal.NotInProduction))]
    [TestCase(ReleaseStatus.CUT, true, null, true, typeof(StepRefusal.SmokeNotPassed))]
    [TestCase(ReleaseStatus.CUT, true, SmokeTestResult.FAIL, true, typeof(StepRefusal.SmokeNotPassed))]
    [TestCase(ReleaseStatus.CUT, true, SmokeTestResult.PASS, true, typeof(StepRefusal.MustTestUnpassed))]
    [TestCase(ReleaseStatus.CUT, true, SmokeTestResult.PASS, false, null)]
    public void Should_RefuseTheCloseForTheFirstThingMissing(
        ReleaseStatus status, bool inProduction, SmokeTestResult? smoke, bool blocked, Type? refusal)
    {
        string[] blocking = blocked ? ["ACME-2"] : [];

        Assert.That(Kind(ReleaseStepRules.CloseRefusal(status, Version, inProduction, smoke, blocking)), Is.EqualTo(refusal));
    }

    [Test]
    public void Should_NameTheMustTestKeys_When_TheyStopTheClose()
    {
        var refusal = ReleaseStepRules.CloseRefusal(ReleaseStatus.CUT, Version, true, SmokeTestResult.PASS, ["ACME-2", "ACME-9"]);

        Assert.That((refusal as StepRefusal.MustTestUnpassed)?.Keys, Is.EqualTo(new[] { "ACME-2", "ACME-9" }));
    }

    [TestCase(new[] { "ACME-3", "ACME-2" }, null)]
    [TestCase(new[] { "ACME-2" }, typeof(StepRefusal.Changed))]
    [TestCase(new[] { "ACME-1", "ACME-2", "ACME-3" }, typeof(StepRefusal.Changed))]
    [TestCase(new[] { "acme-2", "ACME-3" }, typeof(StepRefusal.Changed))]
    public void Should_CompareTheUnpassedKeysAsASet(string[] shown, Type? refusal)
    {
        IssueForTesting[] issues =
        [
            Tested("ACME-1", IssueTestState.PASSED), Tested("ACME-2", IssueTestState.FAILED),
            Tested("ACME-3", IssueTestState.TO_TEST),
        ];

        Assert.That(Kind(ReleaseStepRules.ListRefusal(shown, issues)), Is.EqualTo(refusal));
    }

    [TestCase(IssueTestState.FAILED, true)]
    [TestCase(IssueTestState.RETEST, true)]
    [TestCase(IssueTestState.TO_TEST, false)]
    [TestCase(IssueTestState.NOT_TESTED, false)]
    [TestCase(IssueTestState.PASSED, false)]
    public void Should_CarryOnlyWhatFailsOrWaitsToBeReTested(IssueTestState state, bool carried) =>
        Assert.That(ReleaseStepRules.Carries(state), Is.EqualTo(carried));

    [Test]
    public void Should_AskNothingAtTheMark_When_TheNeededReleaseIsInProduction() =>
        Assert.That(AskedForNeededInProduction(ReleaseStep.MarkInProduction), Is.Empty);

    [Test]
    public void Should_AskAtTheClose_When_TheNeededReleaseIsOnlyInProduction() =>
        Assert.That(AskedForNeededInProduction(ReleaseStep.Close), Has.Count.EqualTo(1));

    private static IReadOnlyList<NeedPair> AskedForNeededInProduction(ReleaseStep step)
    {
        var link = new Need(
            End(1, Frontend, InRelease(Frontend, inProduction: false)), End(2, Backend, InRelease(Backend, inProduction: true)));

        return ReleaseStepRules.UnacknowledgedNeeds([link], new HashSet<Guid> { Frontend }, step, null);
    }

    [Test]
    public void Should_NameOnlyThePairsNotAcknowledged()
    {
        var needing = End(1, Frontend, InRelease(Frontend, inProduction: false));
        var links = new[] { new Need(needing, End(2, Backend, null)), new Need(needing, End(3, Backend, null)) };

        var pairs = ReleaseStepRules.UnacknowledgedNeeds(
            links, new HashSet<Guid> { Frontend }, ReleaseStep.Close, [new NeedPair("ACME-1", "ACME-2"), null]);

        Assert.That(pairs.Select(pair => (pair.Key, pair.NeedsKey)), Is.EqualTo(new[] { ("ACME-1", "ACME-3") }));
    }

    private static ReleaseRow InRelease(Guid id, bool inProduction)
    {
        var release = ReleaseRow.Create(id, default, default, id, Version, null, null, default, IssueRows.Filed);
        release.MarkCut(default, IssueRows.Filed);
        if (inProduction)
        {
            release.MarkInProduction(default, IssueRows.Filed);
        }

        return release;
    }

    private static NeedEnd End(int number, Guid stack, ReleaseRow? release) => new(
        IssueRow.Create(
            new Guid($"00000000-0000-7000-8000-{100 + number:D12}"), default, default, $"ACME-{number}", number, default, default, null,
            new IssueEdit($"Issue {number}", null, [], Priority.MEDIUM, null, null, null, null, null),
            new IssuePlacement(stack, release?.Id, release is not null), false, default, null, IssueRows.Filed),
        release,
        Failed: false);
}

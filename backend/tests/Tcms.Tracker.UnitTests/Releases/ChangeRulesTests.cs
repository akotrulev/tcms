using Tcms.Http.Contract;
using Tcms.Identity.Persistence;
using Tcms.Tracker.Releases.Changes;
using IdentityRole = Tcms.Identity.Persistence.Role;

namespace Tcms.Tracker.UnitTests.Releases;

/// <summary>Which history rows are which change of a release (plan 051 spec, "The rules → Changes since yesterday").</summary>
[TestFixture]
public sealed class ChangeRulesTests
{
    private static readonly Guid Here = new(1, 0, 0, new byte[8]);

    private static readonly Guid Elsewhere = new(2, 0, 0, new byte[8]);

    private static readonly Guid IssueId = new(3, 0, 0, new byte[8]);

    private static readonly DateTime At = new(2026, 12, 15, 10, 0, 0, DateTimeKind.Utc);

    private static AuditChange Row(
        string action,
        Guid? release = null,
        Guid? previous = null,
        bool? included = null,
        bool fromDone = false,
        bool alreadyTargeted = false) =>
        new(IssueId, "ACME-1", 1, "Refunds", action, At, release, previous, included, fromDone, alreadyTargeted,
            null, null, null, null, null);

    private static IEnumerable<ReleaseChangeKind> Kinds(bool counted, params AuditChange[] rows) =>
        ChangeRules.IssueChanges(rows, Here, counted ? new HashSet<Guid> { IssueId } : [])
            .Select(change => change.Kind);

    [TestCase(ChangeRules.Targeted)]
    [TestCase(ChangeRules.HeldBack)]
    [TestCase(ChangeRules.CarriedOver)]
    public void Should_BeAdded_When_TheIssueIsTargetedAtTheRelease(string action) =>
        Assert.That(Kinds(false, Row(action, Here, Elsewhere)), Is.EqualTo(new[] { ReleaseChangeKind.ISSUE_ADDED }));

    [TestCase(ChangeRules.Targeted)]
    [TestCase(ChangeRules.HeldBack)]
    [TestCase(ChangeRules.CarriedOver)]
    [TestCase(ChangeRules.Left)]
    public void Should_BeRemoved_When_TheIssueStopsTargetingTheRelease(string action) =>
        Assert.That(Kinds(false, Row(action, Elsewhere, Here)), Is.EqualTo(new[] { ReleaseChangeKind.ISSUE_REMOVED }));

    [Test]
    public void Should_BeBuilt_When_TheWorkEntersTheRelease() =>
        Assert.That(Kinds(false, Row(ChangeRules.Included, Here)), Is.EqualTo(new[] { ReleaseChangeKind.ISSUE_BUILT }));

    [Test]
    public void Should_BeRemoved_When_TheWorkLeavesTheRelease() =>
        Assert.That(Kinds(false, Row(ChangeRules.Excluded, Here)), Is.EqualTo(new[] { ReleaseChangeKind.ISSUE_REMOVED }));

    [Test]
    public void Should_SayOnlyAdded_When_ARetargetIntoTheReleaseAlsoTakesTheWorkOut() =>
        Assert.That(
            Kinds(false, Row(ChangeRules.Targeted, Here, Elsewhere), Row(ChangeRules.Excluded, Here)),
            Is.EqualTo(new[] { ReleaseChangeKind.ISSUE_ADDED }));

    [TestCase(ChangeRules.Blocked, ReleaseChangeKind.ISSUE_BLOCKED)]
    [TestCase(ChangeRules.Unblocked, ReleaseChangeKind.ISSUE_UNBLOCKED)]
    public void Should_SayTheMark_When_ACountedIssueIsMarked(string action, ReleaseChangeKind kind) =>
        Assert.That(Kinds(true, Row(action)), Is.EqualTo(new[] { kind }));

    [TestCase(ChangeRules.Blocked)]
    [TestCase(ChangeRules.Unblocked)]
    public void Should_SayNothingOfTheMark_When_TheIssueIsNotCounted(string action) =>
        Assert.That(Kinds(false, Row(action)), Is.Empty);

    [Test]
    public void Should_BeAddedAndBuilt_When_APullRequestMovesAnUntargetedIssueIn() =>
        Assert.That(
            Kinds(false, Row(ChangeRules.Moved, Here, included: true)),
            Is.EqualTo(new[] { ReleaseChangeKind.ISSUE_ADDED, ReleaseChangeKind.ISSUE_BUILT }));

    [Test]
    public void Should_BeBuiltOnly_When_APullRequestMovesATargetingIssueIn() =>
        Assert.That(
            Kinds(false, Row(ChangeRules.Moved, Here, included: true, alreadyTargeted: true)),
            Is.EqualTo(new[] { ReleaseChangeKind.ISSUE_BUILT }));

    [Test]
    public void Should_BeRemoved_When_APullRequestMovesDoneWorkOut() =>
        Assert.That(
            Kinds(false, Row(ChangeRules.Moved, Here, included: false, fromDone: true)),
            Is.EqualTo(new[] { ReleaseChangeKind.ISSUE_REMOVED }));

    [TestCase(true, true)]
    [TestCase(false, false)]
    public void Should_SayNothing_When_APullRequestMoveChangesNothingOfTheRelease(bool included, bool fromDone) =>
        Assert.That(Kinds(true, Row(ChangeRules.Moved, Here, included: included, fromDone: fromDone)), Is.Empty);

    [Test]
    public void Should_SayNothing_When_TheRowNamesAnotherRelease() =>
        Assert.That(
            Kinds(true, Row(ChangeRules.Included, Elsewhere), Row(ChangeRules.Moved, Elsewhere, included: true)), Is.Empty);

    [Test]
    public void Should_BeTheServerAgent_When_ItsUserActed() =>
        Assert.That(
            ChangeRules.ActorKindOf(Here, IssueId, "SERVER_AGENT", null, IdentityRole.AgentId, HomeActorKind.PERSON),
            Is.EqualTo(HomeActorKind.SERVER_AGENT));

    [Test]
    public void Should_BeTheAssistant_When_TheInAppTokenActed() =>
        Assert.That(
            ChangeRules.ActorKindOf(Here, IssueId, "PERSON", ApiTokenPurpose.InAppAssistant, null, HomeActorKind.PERSON),
            Is.EqualTo(HomeActorKind.ASSISTANT));

    [Test]
    public void Should_BeTheAssistant_When_AnAgentTokenActed() =>
        Assert.That(
            ChangeRules.ActorKindOf(Here, IssueId, "PERSON", "API", IdentityRole.AgentId, HomeActorKind.PERSON),
            Is.EqualTo(HomeActorKind.ASSISTANT));

    [Test]
    public void Should_BeCi_When_AnAutomationTokenActed() =>
        Assert.That(
            ChangeRules.ActorKindOf(null, IssueId, null, "API", IdentityRole.AutomationServiceId, HomeActorKind.PERSON),
            Is.EqualTo(HomeActorKind.CI));

    [TestCase(HomeActorKind.PULL_REQUEST)]
    [TestCase(HomeActorKind.PERSON)]
    public void Should_BeTheGivenKind_When_NobodyIsNamed(HomeActorKind noActor) =>
        Assert.That(ChangeRules.ActorKindOf(null, null, null, null, null, noActor), Is.EqualTo(noActor));

    [Test]
    public void Should_BeAPerson_When_AUserActedWithoutAToken() =>
        Assert.That(
            ChangeRules.ActorKindOf(Here, null, "PERSON", null, null, HomeActorKind.PULL_REQUEST),
            Is.EqualTo(HomeActorKind.PERSON));
}

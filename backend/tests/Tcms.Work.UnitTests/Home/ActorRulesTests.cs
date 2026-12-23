using Tcms.Http.Contract;
using Tcms.Work.Home;

namespace Tcms.Work.UnitTests.Home;

/// <summary>Who made a change, what counts as one and which finished an issue (plan 049 TP-094, TP-095).</summary>
[TestFixture]
public sealed class ActorRulesTests
{
    private static readonly Guid Nora = new("0199b000-0000-7000-8000-000000000001");
    private static readonly Guid Milo = new("0199b000-0000-7000-8000-000000000002");
    private static readonly Guid Token = new("0199b000-0000-7000-8000-000000000003");
    private static readonly Guid Issue = new("0199b000-0000-7000-8000-000000000004");
    private static readonly Guid SecondIssue = new("0199b000-0000-7000-8000-000000000005");
    private static readonly Guid AgentRole = new("10000000-0000-4000-8000-000000000008");
    private static readonly Guid AutomationRole = new("10000000-0000-4000-8000-000000000005");
    private static readonly Guid MemberRole = new("10000000-0000-4000-8000-000000000002");
    private static readonly DateTimeOffset T0 = new(2026, 12, 16, 9, 0, 0, TimeSpan.Zero);

    private static IEnumerable<TestCaseData> Actors()
    {
        yield return Who("the server agent's user, whatever its token says",
            new ChangeActor(Nora, Token, "SERVER_AGENT", "IN_APP_ASSISTANT", AutomationRole), HomeActorKind.SERVER_AGENT);
        yield return Who("the in-app assistant's token",
            new ChangeActor(Nora, Token, "PERSON", "IN_APP_ASSISTANT", MemberRole), HomeActorKind.ASSISTANT);
        yield return Who("the in-app purpose before the automation role",
            new ChangeActor(Nora, Token, "PERSON", "IN_APP_ASSISTANT", AutomationRole), HomeActorKind.ASSISTANT);
        yield return Who("a token of the Agent role",
            new ChangeActor(Nora, Token, "PERSON", "API", AgentRole), HomeActorKind.ASSISTANT);
        yield return Who("a token of the Automation Service role",
            new ChangeActor(Nora, Token, "PERSON", "API", AutomationRole), HomeActorKind.CI);
        yield return Who("no actor and no token",
            new ChangeActor(null, null, null, null, null), HomeActorKind.PULL_REQUEST);
        yield return Who("a session", new ChangeActor(Nora, null, "PERSON", null, null), HomeActorKind.PERSON);
        yield return Who("a personal token", new ChangeActor(Nora, Token, "PERSON", "API", MemberRole), HomeActorKind.PERSON);
        yield return Who("a token and no user", new ChangeActor(null, Token, null, "API", MemberRole), HomeActorKind.PERSON);
        yield return Who("no change on record", null, HomeActorKind.PERSON);
    }

    [TestCaseSource(nameof(Actors))]
    public void Should_SayWhoActed_When_TheFirstRuleThatAppliesIsRead(object? actor, HomeActorKind expected) =>
        Assert.That(ActorRules.KindOf((ChangeActor?)actor), Is.EqualTo(expected));

    [TestCase(HomeActorKind.SERVER_AGENT, true)]
    [TestCase(HomeActorKind.ASSISTANT, true)]
    [TestCase(HomeActorKind.PERSON, false)]
    [TestCase(HomeActorKind.PULL_REQUEST, false)]
    [TestCase(HomeActorKind.CI, false)]
    public void Should_CountAsAi_When_AnAssistantOrTheServerAgentActed(HomeActorKind kind, bool expected) =>
        Assert.That(ActorRules.IsAi(kind), Is.EqualTo(expected));

    [Test]
    public void Should_CountOneChange_When_RowsShareTheIssueTheInstantTheUserAndTheToken()
    {
        var changes = ActorRules.Changes(
        [
            Row(Issue, 0, Nora, null, "issue.moved"),
            Row(Issue, 0, Nora, null, "issue.unblocked"),
        ]);

        Assert.That(changes, Has.Count.EqualTo(1));
    }

    private static IEnumerable<TestCaseData> SecondRows()
    {
        yield return Second("another issue", Row(SecondIssue, 0, Nora, null));
        yield return Second("another instant", Row(Issue, 1, Nora, null));
        yield return Second("another user", Row(Issue, 0, Milo, null));
        yield return Second("another token", Row(Issue, 0, Nora, Token));
    }

    [TestCaseSource(nameof(SecondRows))]
    public void Should_CountTwoChanges_When_TheRowsDifferIn(object second) =>
        Assert.That(ActorRules.Changes([Row(Issue, 0, Nora, null), (IssueAuditRow)second]), Has.Count.EqualTo(2));

    [TestCase("issue.close_refused")]
    [TestCase("issue.move_refused")]
    [TestCase("issue.merge_waiting")]
    public void Should_CountNoChange_When_TheRowChangedNothing(string action) =>
        Assert.That(ActorRules.Changes([Row(Issue, 0, Nora, null, action)]), Is.Empty);

    [Test]
    public void Should_TakeTheChangeAtTheInstantTheStatusBegan_When_ALaterOneFollows()
    {
        var changes = ActorRules.Changes([Row(Issue, 0, Nora, null), Row(Issue, 1, Milo, null), Row(Issue, 2, Nora, null)]);

        var finish = ActorRules.FinishOf(changes, T0.AddMinutes(1));

        Assert.That(finish?.Actor.UserId, Is.EqualTo(Milo));
    }

    [Test]
    public void Should_TakeTheLastAtThatInstant_When_TwoActorsChangedItThen()
    {
        var changes = ActorRules.Changes([Row(Issue, 0, Nora, null), Row(Issue, 0, Milo, null)]);

        var finish = ActorRules.FinishOf(changes, T0);

        Assert.That(finish?.Actor.UserId, Is.EqualTo(Milo));
    }

    [Test]
    public void Should_TakeTheNewestChange_When_NoneWasMadeAtTheInstantTheStatusBegan()
    {
        var changes = ActorRules.Changes([Row(Issue, 0, Nora, null), Row(Issue, 2, Milo, null)]);

        var finish = ActorRules.FinishOf(changes, T0.AddMinutes(1));

        Assert.That(finish?.At, Is.EqualTo(T0.AddMinutes(2)));
    }

    [Test]
    public void Should_FindNoFinish_When_TheIssueHasNoChange() =>
        Assert.That(ActorRules.FinishOf([], T0), Is.Null);

    private static IssueAuditRow Row(
        Guid issue, int minutesAfter, Guid user, Guid? token, string action = "issue.updated") =>
        new(issue, T0.AddMinutes(minutesAfter), action, user, token, "PERSON", token is null ? null : "API", null);

    private static TestCaseData Who(string name, object? actor, HomeActorKind expected) =>
        new TestCaseData(actor, expected).SetName($"{{m}}({name})");

    private static TestCaseData Second(string name, object row) => new TestCaseData(row).SetName($"{{m}}({name})");
}

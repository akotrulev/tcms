using Tcms.Http.Contract;
using Tcms.Tracker.Boards;
using Tcms.Tracker.Issues;

namespace Tcms.Tracker.UnitTests.Boards;

/// <summary>What a <c>stackId</c> on a card dropped into In release does to an issue (plan 037 §2, OQ8).</summary>
[TestFixture]
public sealed class StackDropTests
{
    private static readonly Guid Backend = CardWorld.Id(1);
    private static readonly Guid Frontend = CardWorld.Id(2);
    private static readonly ReleaseSlot FrontendOpen = new(CardWorld.Id(12), Frontend, "2.0.0", ReleaseStatus.OPEN);

    private static StackFacts Facts(Guid id, bool archived = false) =>
        new(id, id == Backend ? "Backend" : "Frontend", archived, archived ? null : FrontendOpen);

    [Test]
    public void Should_GiveAnUnstackedIssueTheNamedStack()
    {
        var drop = StackDrop.Decide(false, IssuePlacement.None, Facts(Frontend));

        Assert.That(drop, Is.EqualTo(new StackDrop.Use(new IssuePlacement(Frontend, null, false), Facts(Frontend))));
    }

    [Test]
    public void Should_RefuseTheWrongStack_When_TheIssueAlreadyHasAnother()
    {
        var drop = StackDrop.Decide(false, new IssuePlacement(Backend, null, false), Facts(Frontend));

        Assert.That(drop, Is.EqualTo(new StackDrop.Refused(IssueReleaseRules.ReleaseWrongStack, ReleaseRefusals.WrongStackDetail)));
    }

    [Test]
    public void Should_IgnoreTheStack_When_ItIsTheIssuesOwn() =>
        Assert.That(StackDrop.Decide(false, new IssuePlacement(Backend, null, false), Facts(Backend)), Is.InstanceOf<StackDrop.Ignored>());

    [Test]
    public void Should_RefuseAnArchivedStack_When_TheIssueHasNone() =>
        Assert.That(
            StackDrop.Decide(false, IssuePlacement.None, Facts(Frontend, archived: true)),
            Is.EqualTo(new StackDrop.Refused(IssueReleaseRules.StackArchived, ReleaseRefusals.ArchivedDetail)));

    [Test]
    public void Should_SayUnknown_When_TheProjectHasNoSuchStack() =>
        Assert.That(StackDrop.Decide(false, IssuePlacement.None, null), Is.InstanceOf<StackDrop.Unknown>());

    [Test]
    public void Should_LeaveAnEpicAlone_Whatever_TheStack() =>
        Assert.Multiple(() =>
        {
            Assert.That(StackDrop.Decide(true, IssuePlacement.None, Facts(Frontend)), Is.InstanceOf<StackDrop.Ignored>());
            Assert.That(StackDrop.Decide(true, IssuePlacement.None, null), Is.InstanceOf<StackDrop.Ignored>());
        });

    [Test]
    public void Should_Throw_When_NoPlacementIsGiven() =>
        Assert.Throws<ArgumentNullException>(() => StackDrop.Decide(false, null!, null));
}

using Tcms.Http.Contract;
using Tcms.Tracker.Issues;
using IssueRow = Tcms.Tracker.Persistence.Issue;
using IssueStatusRow = Tcms.Tracker.Persistence.IssueStatus;
using ReleaseRow = Tcms.Tracker.Persistence.Release;

namespace Tcms.Tracker.UnitTests.Issues;

/// <summary>Which two issues may be linked, and the shapes a read of their needs serves.</summary>
[TestFixture]
public sealed class IssueNeedsTests
{
    private static readonly Guid Status = new("00000000-0000-7000-8000-000000000001");
    private static readonly Guid Backend = new("00000000-0000-7000-8000-000000000002");
    private static readonly Guid Frontend = new("00000000-0000-7000-8000-000000000003");
    private static readonly Guid Open = new("00000000-0000-7000-8000-000000000004");

    private static IssueRow Issue(int number, Guid? stack, Guid? release = null, bool included = false) => IssueRow.Create(
        new Guid($"00000000-0000-7000-8000-{100 + number:D12}"), default, default, $"ACME-{number}", number, default, Status, null,
        new IssueEdit($"Issue {number}", null, [], Priority.MEDIUM, null, null, null, null, null),
        new IssuePlacement(stack, release, included), false, default, null, IssueRows.Filed);

    private static ReleaseRow OpenRelease() =>
        ReleaseRow.Create(Open, default, default, Backend, "2.5.0", null, null, default, IssueRows.Filed);

    private static IssueNeeds Needs(params Need[] links) => new(
        links,
        new Dictionary<Guid, IssueStatusRow>
        {
            [Status] = IssueStatusRow.Create(Status, default, default, "Doing", IssueStatusKind.IN_PROGRESS, 1),
        },
        new Dictionary<Guid, StackRef> { [Backend] = new(Backend, "Backend"), [Frontend] = new(Frontend, "Frontend") });

    private static Need Link(IssueRow needing, IssueRow needed) => new(new NeedEnd(needing, null, Failed: false), new NeedEnd(needed, null, Failed: false));

    [Test]
    public void Should_OrderByTheOtherIssuesNumber_When_AnIssueNeedsSeveral()
    {
        var web = Issue(5, Frontend);

        var needs = Needs(Link(web, Issue(11, Backend)), Link(web, Issue(2, Backend)));

        Assert.That(needs.NeedsOf(web.Id).Select(link => link.Key), Is.EqualTo(new[] { "ACME-2", "ACME-11" }));
    }

    [Test]
    public void Should_OrderByTheOtherIssuesNumber_When_AnIssueIsNeededBySeveral()
    {
        var api = Issue(2, Backend);

        var needs = Needs(Link(Issue(8, Frontend), api), Link(Issue(4, Frontend), api));

        Assert.That(needs.NeededByOf(api.Id).Select(link => link.Key), Is.EqualTo(new[] { "ACME-4", "ACME-8" }));
    }

    [Test]
    public void Should_OrderPairsByTheNeedingThenTheNeededNumber_When_AllAreListed()
    {
        var (five, eight) = (Issue(5, Frontend), Issue(8, Frontend));
        var (two, six) = (Issue(2, Backend), Issue(6, Backend));

        var pairs = Needs(Link(eight, two), Link(five, six), Link(five, two)).Pairs();

        Assert.That(
            pairs.Select(pair => (pair.Issue.Key, pair.Needs.Key)),
            Is.EqualTo(new[] { ("ACME-5", "ACME-2"), ("ACME-5", "ACME-6"), ("ACME-8", "ACME-2") }));
    }

    [Test]
    public void Should_NameTheReleaseAndStack_When_TheOtherIssuesWorkIsInARelease()
    {
        var web = Issue(5, Frontend);
        var api = Issue(2, Backend, Open, included: true);

        var link = Needs(new Need(new NeedEnd(web, null, Failed: false), new NeedEnd(api, OpenRelease(), Failed: false))).NeedsOf(web.Id).Single();

        Assert.Multiple(() =>
        {
            Assert.That(link.Stage, Is.EqualTo(NeedStage.OPEN));
            Assert.That(link.ReleaseId, Is.EqualTo(Open));
            Assert.That(link.Version, Is.EqualTo("2.5.0"));
            Assert.That(link.Stack?.Name, Is.EqualTo("Backend"));
            Assert.That(link.Behind, Is.False);
        });
    }

    [Test]
    public void Should_NameNoRelease_When_TheOtherIssueOnlyTargetsOne()
    {
        var web = Issue(5, Frontend);
        var api = Issue(2, Backend, Open);

        var link = Needs(new Need(new NeedEnd(web, null, Failed: false), new NeedEnd(api, OpenRelease(), Failed: false))).NeedsOf(web.Id).Single();

        Assert.Multiple(() =>
        {
            Assert.That(link.Stage, Is.EqualTo(NeedStage.NOT_IN_RELEASE));
            Assert.That(link.ReleaseId, Is.Null);
            Assert.That(link.Version, Is.Null);
            Assert.That(link.Behind, Is.True);
        });
    }

    [Test]
    public void Should_NameNoStack_When_TheOtherIssuesStackWasCleared()
    {
        var web = Issue(5, Frontend);

        var link = Needs(Link(web, Issue(2, stack: null))).NeedsOf(web.Id).Single();

        Assert.That(link.Stack, Is.Null);
    }

    [Test]
    public void Should_MarkTheCardNeedOnBothEnds_When_TheNeededIssueIsBehind()
    {
        var web = Issue(5, Frontend);
        var api = Issue(2, Backend);

        var needs = Needs(Link(web, api));

        Assert.Multiple(() =>
        {
            Assert.That(needs.CardNeedsOf(web.Id), Is.EqualTo(new[] { new CardNeed(true, "ACME-2") }));
            Assert.That(needs.CardNeededByOf(api.Id), Is.EqualTo(new[] { new CardNeed(true, "ACME-5") }));
            Assert.That(needs.CardNeedsOf(api.Id), Is.Empty);
        });
    }

    [Test]
    public void Should_Allow_When_TheStacksDiffer() =>
        Assert.That(IssueNeedService.Refusal(Issue(5, Frontend), Issue(2, Backend)), Is.Null);

    [Test]
    public void Should_RefuseNeedSameIssue_When_AnIssueWouldNeedItself()
    {
        var issue = Issue(5, stack: null);

        Assert.That(IssueNeedService.Refusal(issue, issue)?.Type, Is.EqualTo("need-same-issue"));
    }

    [Test]
    public void Should_NameTheNeedingIssue_When_ItHasNoStack()
    {
        var refusal = IssueNeedService.Refusal(Issue(10, stack: null), Issue(2, Backend));

        Assert.Multiple(() =>
        {
            Assert.That(refusal?.Type, Is.EqualTo("need-without-stack"));
            Assert.That(refusal?.Detail, Does.StartWith("ACME-10 "));
        });
    }

    [Test]
    public void Should_NameTheNeededIssue_When_ItHasNoStack()
    {
        var refusal = IssueNeedService.Refusal(Issue(5, Frontend), Issue(10, stack: null));

        Assert.Multiple(() =>
        {
            Assert.That(refusal?.Type, Is.EqualTo("need-without-stack"));
            Assert.That(refusal?.Detail, Does.StartWith("ACME-10 "));
        });
    }

    [Test]
    public void Should_RefuseNeedSameStack_When_BothAreOfOneStack() =>
        Assert.That(IssueNeedService.Refusal(Issue(5, Frontend), Issue(8, Frontend))?.Type, Is.EqualTo("need-same-stack"));
}
